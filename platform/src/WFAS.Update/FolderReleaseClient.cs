using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WFAS.Update
{
    // Transport only. The caller still applies the existing store, manifest,
    // publisher trust, metadata compatibility and safe-idle policies.
    public interface IReleaseClient : IDisposable
    {
        Task<ReleaseOffer> CheckAsync(ReleaseIdentity active,CancellationToken token);
        Task<ReleaseOffer> CheckChannelSwitchAsync(ReleaseIdentity active,CancellationToken token);
        Task<VerifiedPackage> DownloadAsync(ReleaseOffer offer,PackageLayout layout,CancellationToken token);
    }

    // An explicitly configured, administrator-controlled folder is the trust
    // boundary. SHA256 establishes byte integrity, not publisher identity.
    // latest.txt is the canonical ReleaseDescriptor. It is published last;
    // immutable version directories contain the matching descriptor and ZIP.
    public sealed class FolderReleaseClient : IReleaseClient
    {
        readonly string target,product;
        readonly int year;
        readonly Channel channel;
        readonly FolderReleaseIo io=new FolderReleaseIo();
        public FolderReleaseClient(string root,string product,int year,Channel channel)
        {
            if(product!="WFAS_Tools"&&product!="PBCord"&&product!="WFAS_Calculations")
                throw new ArgumentException(nameof(product));
            if(year<2024||year>2027||!Enum.IsDefined(typeof(Channel),channel))
                throw new ArgumentException("Target or channel");
            root=FolderReleaseIo.Root(root);
            this.product=product;this.year=year;this.channel=channel;
            target=Path.Combine(Path.GetFullPath(root),product,channel.ToString(),"Revit"+year);
        }
        string VersionDirectory(ReleaseIdentity id)=>Path.Combine(target,id.Version.ToString(3));
        ReleaseDescriptor Pointer(CancellationToken token)
        {
            var d=ReleaseDescriptor.Decode(FolderReleaseIo.Read(Path.Combine(target,"latest.txt"),4096,null,token,true));
            var id=d.Identity;
            if(id.Product!=product||id.RevitYear!=year||id.Channel!=channel)
                throw new InvalidDataException("Пакет другого продукта, года или канала.");
            return d;
        }
        static string Stem(ReleaseIdentity id)=>ReleaseDescriptor.AssetStem(id.Product,id.RevitYear,id.Version);
        void RequireSame(ReleaseDescriptor expected,ReleaseDescriptor actual)
        {
            if(!expected.Encode().SequenceEqual(actual.Encode()))
                throw new InvalidDataException("Опубликованная версия изменилась. Повторите проверку.");
        }
        void RequireDescriptor(ReleaseDescriptor d,CancellationToken token)
        {
            var path=Path.Combine(VersionDirectory(d.Identity),Stem(d.Identity)+"-release.txt");
            RequireSame(d,ReleaseDescriptor.Decode(FolderReleaseIo.Read(path,4096,null,token)));
        }
        ReleaseOffer Check(ReleaseIdentity active,bool switching,CancellationToken token)
        {
            if(active==null||active.Product!=product||active.RevitYear!=year||(active.Channel!=channel)!=switching)
                throw new ArgumentException("Active target or channel");
            var d=Pointer(token);var id=d.Identity;
            if(!switching){
                if(id.Version<active.Version)return null;
                if(id.Version==active.Version){
                    if(!id.Equals(active))throw new InvalidDataException("Опубликованная версия совпадает по номеру, но отличается по SHA256.");
                    return null;
                }
            }
            RequireDescriptor(d,token);
            string name=Stem(id)+".zip",path=Path.Combine(VersionDirectory(id),name);
            FolderReleaseIo.Ordinary(path,token);
            long size=new FileInfo(path).Length;
            if(size<=0||size>PackageVerifier.MaxArchiveBytes)throw new InvalidDataException("Недопустимый размер ZIP.");
            RequireSame(d,Pointer(token));
            return new ReleaseOffer(d,name,size);
        }
        public Task<ReleaseOffer> CheckAsync(ReleaseIdentity active,CancellationToken token)
            =>io.Run(ct=>Check(active,false,ct),token);
        public Task<ReleaseOffer> CheckChannelSwitchAsync(ReleaseIdentity active,CancellationToken token)
            =>io.Run(ct=>Check(active,true,ct),token);
        public Task<VerifiedPackage> DownloadAsync(ReleaseOffer offer,PackageLayout layout,CancellationToken token)
        {
            if(offer==null||layout==null)throw new ArgumentNullException();
            return io.Run(ct=>{
                var d=offer.Descriptor;var id=d.Identity;
                if(id.Product!=product||id.RevitYear!=year||id.Channel!=channel||offer.ZipName!=Stem(id)+".zip")
                    throw new InvalidDataException("Недопустимый пакет.");
                RequireSame(d,Pointer(ct));RequireDescriptor(d,ct);
                var bytes=FolderReleaseIo.Read(Path.Combine(VersionDirectory(id),offer.ZipName),PackageVerifier.MaxArchiveBytes,offer.ZipSize,ct);
                var verified=PackageVerifier.Verify(bytes,id,layout);
                RequireDescriptor(d,ct);RequireSame(d,Pointer(ct));
                ct.ThrowIfCancellationRequested();
                return verified;
            },token);
        }
        public void Dispose(){} // no retained handles; caller owns cancellation
    }
}
