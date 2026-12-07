using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace WFAS.Update
{
    // Public GitHub Releases only. Repository is fixed by product identity;
    // no user-supplied URL, credentials, arbitrary command or process launch.
    public sealed class ReleaseDescriptor
    {
        public ReleaseIdentity Identity { get; }
        public string Tag { get; }
        public string Commit { get; }
        public ReleaseDescriptor(ReleaseIdentity identity,string tag,string commit)
        {
            Identity=identity??throw new ArgumentNullException(nameof(identity));
            if(tag!=TagFor(identity.Version,identity.Channel)||commit==null||
                !Regex.IsMatch(commit,@"\A[0-9a-f]{40}\z"))throw new ArgumentException("Release tag or commit");
            Tag=tag;Commit=commit;
        }
        public static string TagFor(Version version,Channel channel)
        {
            if(version==null||version.Build<0||version.Revision!=-1||!Enum.IsDefined(typeof(Channel),channel))
                throw new ArgumentException("Release version or channel");
            return "v"+version.ToString(3)+(channel==Channel.Alpha?"-alpha":"");
        }
        public static string AssetStem(string product,int year,Version version)=>product+"-v"+version.ToString(3)+"-Revit"+year;
        public byte[] Encode()=>Encoding.ASCII.GetBytes("WFAS-UPDATE-2-RELEASE-1\n"+Tag+"\n"+Commit+"\n"+StateCodec.Identity(Identity)+"\n");
        public static ReleaseDescriptor Decode(byte[] bytes)
        {
            var rows=StateCodec.Text(bytes,4096).Split('\n');
            if(rows.Length!=5||rows[0]!="WFAS-UPDATE-2-RELEASE-1")throw new InvalidDataException("Release descriptor format");
            var descriptor=new ReleaseDescriptor(StateCodec.ParseIdentity(rows[3]),rows[1],rows[2]);
            if(!descriptor.Encode().SequenceEqual(bytes))throw new InvalidDataException("Noncanonical release descriptor");
            return descriptor;
        }
    }

    public sealed class ReleaseOffer
    {
        public ReleaseDescriptor Descriptor { get; }
        internal string ZipName { get; }
        internal long ZipSize { get; }
        internal ReleaseOffer(ReleaseDescriptor descriptor,string zipName,long size)
        {Descriptor=descriptor;ZipName=zipName;ZipSize=size;}
    }

    public sealed class GitHubReleaseClient : IReleaseClient
    {
        readonly string product;
        readonly int year;
        readonly Channel channel;
        readonly GitHubReleaseTransport wire;
        public GitHubReleaseClient(string product,int year,Channel channel)
            :this(product,year,channel,GitHubReleaseTransport.CreateHandler()){}
        internal GitHubReleaseClient(string product,int year,Channel channel,HttpMessageHandler handler)
        {
            if(year<2024||year>2027||!Enum.IsDefined(typeof(Channel),channel))throw new ArgumentException("Target or channel");
            wire=new GitHubReleaseTransport(product,handler);
            this.product=product;this.year=year;this.channel=channel;
        }
        public void Dispose()=>wire.Dispose();
        bool TryVersion(GitHubReleaseTransport.ReleaseRow row,out Version version)
        {
            version=null;
            if(row.Draft||row.Prerelease!=(channel==Channel.Alpha)||row.Tag==null||
                !Regex.IsMatch(row.Tag,channel==Channel.Alpha?@"\Av[0-9]+\.[0-9]+\.[0-9]+-alpha\z":@"\Av[0-9]+\.[0-9]+\.[0-9]+\z"))return false;
            string text=row.Tag.Substring(1);
            if(channel==Channel.Alpha)text=text.Substring(0,text.Length-6);
            return Version.TryParse(text,out version)&&version!=new Version(0,0,0)&&ReleaseDescriptor.TagFor(version,channel)==row.Tag;
        }
        // Select highest numeric version in the requested channel, never
        // fall back silently to a lower version with an incomplete asset set.
        // A bounded listing that cannot be exhausted fails closed.
        public Task<ReleaseOffer> CheckAsync(ReleaseIdentity active,CancellationToken token)=>CheckInternal(active,false,token);
        public Task<ReleaseOffer> CheckChannelSwitchAsync(ReleaseIdentity active,CancellationToken token)=>CheckInternal(active,true,token);
        async Task<ReleaseOffer> CheckInternal(ReleaseIdentity active,bool switchChannel,CancellationToken token)
        {
            if(active==null||active.Product!=product||active.RevitYear!=year||(active.Channel!=channel)!=switchChannel)throw new ArgumentException("Active target or channel");
            var matches=new List<KeyValuePair<Version,GitHubReleaseTransport.ReleaseRow>>();
            bool ended=false;
            for(int page=1;page<=GitHubReleaseTransport.MaxPages;page++){
                var rows=GitHubReleaseTransport.Parse(await wire.Read(wire.ListUri(page),GitHubReleaseTransport.MaxListBytes,null,false,token).ConfigureAwait(false));
                foreach(var row in rows)if(TryVersion(row,out var version))matches.Add(new KeyValuePair<Version,GitHubReleaseTransport.ReleaseRow>(version,row));
                if(rows.Length<GitHubReleaseTransport.PageSize){ended=true;break;}
            }
            if(!ended)throw new InvalidDataException("Release listing exceeds bounded scan");
            if(matches.GroupBy(x=>x.Key).Any(g=>g.Count()!=1))throw new InvalidDataException("Duplicate release version");
            var newest=matches.OrderByDescending(x=>x.Key).FirstOrDefault();
            if(newest.Key==null||(!switchChannel&&newest.Key<=active.Version))return null;
            string stem=ReleaseDescriptor.AssetStem(product,year,newest.Key);
            var rowNew=newest.Value;
            var descriptorAsset=GitHubReleaseTransport.Asset(rowNew,stem+"-release.txt",4096);
            var zip=GitHubReleaseTransport.Asset(rowNew,stem+".zip",PackageVerifier.MaxArchiveBytes);
            var bytes=await wire.Read(wire.AssetUri(rowNew.Tag,descriptorAsset.Name),4096,descriptorAsset.Size,true,token).ConfigureAwait(false);
            if("sha256:"+PackageVerifier.Sha256(bytes)!=descriptorAsset.Digest)throw new InvalidDataException("Descriptor asset SHA256");
            var descriptor=ReleaseDescriptor.Decode(bytes);
            var id=descriptor.Identity;
            if(descriptor.Tag!=rowNew.Tag||id.Version!=newest.Key||id.Product!=product||id.RevitYear!=year||
                id.Channel!=channel||"sha256:"+id.ArchiveHash!=zip.Digest)
                throw new InvalidDataException("Release identity differs from GitHub asset");
            await wire.RequireTagCommit(descriptor.Tag,descriptor.Commit,token).ConfigureAwait(false);
            return new ReleaseOffer(descriptor,zip.Name,zip.Size);
        }
        // HTTPS/repository binding plus digest integrity are not independent
        // publisher authentication. Release approval and IT signature rules
        // must be applied by the integration before staging/loading.
        public async Task<VerifiedPackage> DownloadAsync(ReleaseOffer offer,PackageLayout layout,CancellationToken token)
        {
            if(offer==null||layout==null)throw new ArgumentNullException();
            var id=offer.Descriptor.Identity;
            if(id.Product!=product||id.RevitYear!=year||id.Channel!=channel||
                offer.ZipName!=ReleaseDescriptor.AssetStem(product,year,id.Version)+".zip")
                throw new InvalidDataException("Wrong offer target");
            await wire.RequireTagCommit(offer.Descriptor.Tag,offer.Descriptor.Commit,token).ConfigureAwait(false);
            var bytes=await wire.Read(wire.AssetUri(offer.Descriptor.Tag,offer.ZipName),PackageVerifier.MaxArchiveBytes,offer.ZipSize,true,token).ConfigureAwait(false);
            var verified=PackageVerifier.Verify(bytes,id,layout);
            // Detect a tag moved during the transfer, not just before it.
            await wire.RequireTagCommit(offer.Descriptor.Tag,offer.Descriptor.Commit,token).ConfigureAwait(false);
            return verified;
        }
    }
}
