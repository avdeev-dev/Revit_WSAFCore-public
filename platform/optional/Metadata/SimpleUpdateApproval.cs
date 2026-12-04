using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WFAS.HotUpdate
{
    // Local publisher approval, NOT a signature or a trust root. Never read this
    // from a downloaded ZIP. Only the trusted local publisher creates it after
    // package checks and explicit approval. No Revit API or PE parser here.
    internal sealed class SimpleUpdateApproval
    {
        internal const int MaxText = 1024;
        internal const int MaxDll = 64 * 1024 * 1024;
        internal readonly string Product, Year, Channel, RequestId, PackageHash,
            LoaderHash, BaselineHash, CandidateHash, Operation;
        internal readonly Version BaselineVersion, CandidateVersion;
        internal SimpleUpdateApproval(string product,string year,string channel,string requestId,
            string packageHash,string loaderHash,string baselineHash,string candidateHash,
            string operation,Version baselineVersion,Version candidateVersion)
        {
            Product=product;Year=year;Channel=channel;RequestId=requestId;PackageHash=packageHash;
            LoaderHash=loaderHash;BaselineHash=baselineHash;CandidateHash=candidateHash;
            Operation=operation;BaselineVersion=baselineVersion;CandidateVersion=candidateVersion;
            Guid id;
            if((product!="WFAS_Tools"&&product!="PBCord")||
                (year!="2024"&&year!="2025"&&year!="2026"&&year!="2027")||
                (channel!="Alpha"&&channel!="Stable")||
                !Guid.TryParseExact(requestId,"N",out id)||id==Guid.Empty||id.ToString("N")!=requestId||
                !new[]{packageHash,loaderHash,baselineHash,candidateHash}.All(IsHash)||
                baselineHash==candidateHash||!ValidVersion(baselineVersion)||!ValidVersion(candidateVersion)||
                (operation=="upgrade"?candidateVersion<=baselineVersion:
                    operation=="rollback"?candidateVersion>=baselineVersion:true))
                throw new InvalidDataException("Invalid Simple approval.");
        }
        static bool ValidVersion(Version value) { return value!=null&&value.Revision==0&&value>new Version(0,0,0,0); }
        static bool IsHash(string value) { return value!=null&&value.Length==64&&value.All(c=>(c>='0'&&c<='9')||(c>='A'&&c<='F')); }
        internal static string Hash(byte[] bytes)
        {
            if(bytes==null||bytes.Length==0||bytes.Length>MaxDll)throw new InvalidDataException("DLL size.");
            using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","");
        }
        internal string Canonical() { return string.Join("\n",new[]{"WFAS-SIMPLE-1",Product,Year,Channel,RequestId,
            PackageHash,LoaderHash,BaselineHash,CandidateHash,Operation,BaselineVersion.ToString(4),CandidateVersion.ToString(4)})+"\n"; }
        internal static SimpleUpdateApproval Parse(byte[] bytes)
        {
            if(bytes==null||bytes.Length==0||bytes.Length>MaxText||bytes.Any(b=>b>127))
                throw new InvalidDataException("Approval size or encoding.");
            string text=Encoding.ASCII.GetString(bytes);
            var rows=text.Split('\n');
            Version baseline,candidate;
            if(rows.Length!=13||rows[0]!="WFAS-SIMPLE-1"||rows[12]!=""||
                !Version.TryParse(rows[10],out baseline)||!Version.TryParse(rows[11],out candidate))
                throw new InvalidDataException("Approval format.");
            var value=new SimpleUpdateApproval(rows[1],rows[2],rows[3],rows[4],rows[5],rows[6],
                rows[7],rows[8],rows[9],baseline,candidate);
            if(value.Canonical()!=text)throw new InvalidDataException("Noncanonical approval.");
            return value;
        }
        // Caller supplies independently established request fields and active bytes.
        // Never infer a trusted channel, package digest, baseline or request id from
        // the approval itself. Recheck under existing single-writer/idle gate.
        internal Version Require(string product,string year,string channel,string requestId,string packageHash,
            string operation,Version activeVersion,Version requestedVersion,byte[] loader,byte[] active,byte[] candidate)
        {
            if(Product!=product||Year!=year||Channel!=channel||RequestId!=requestId||PackageHash!=packageHash||
                Operation!=operation||BaselineVersion!=activeVersion||CandidateVersion!=requestedVersion||
                LoaderHash!=Hash(loader)||BaselineHash!=Hash(active)||CandidateHash!=Hash(candidate))
                throw new InvalidDataException("Simple approval does not match exact request/session bytes.");
            return CandidateVersion;
        }
    }
}
