using System;
using System.IO;
using System.Linq;
using System.Text;
using WFAS.HotUpdate;

namespace WFAS.MetadataWorker
{
    // One request per process. No candidate file path, assembly load, network or installation.
    internal static class Program
    {
        static readonly byte[] Magic=Encoding.ASCII.GetBytes("WFASPE1\n");
        static int Main(string[] args)
        {
            try
            {
                if(args.Length==1 && args[0]=="--self-test")
                {
                    SelfTest(); Console.WriteLine("WFASPE1 SELFTEST OK"); return 0;
                }
                if(args.Length!=0)throw new InvalidDataException("Unexpected arguments.");
                using(var input=Console.OpenStandardInput())
                using(var reader=new BinaryReader(input,Encoding.UTF8,true))
                    Console.WriteLine(Evaluate(reader));
                return 0;
            }
            catch(Exception)
            {
                // Fixed response; never return local paths or candidate-controlled strings.
                Console.Error.WriteLine("WFASPE1 REJECT");
                return 1;
            }
        }

        static byte[] Frame(BinaryReader r,bool allowEmpty)
        {
            int length=r.ReadInt32();
            if(length<0 || length>HotContractPeGate.MaxDll || (!allowEmpty&&length==0))
                throw new InvalidDataException("Frame length.");
            byte[] data=r.ReadBytes(length);
            if(data.Length!=length)throw new EndOfStreamException();
            return data;
        }

        internal static string Evaluate(BinaryReader r)
        {
            if(!r.ReadBytes(Magic.Length).SequenceEqual(Magic))throw new InvalidDataException("Protocol.");
            byte productCode=r.ReadByte(),mode=r.ReadByte();
            if((productCode!=1&&productCode!=2)||mode>2)throw new InvalidDataException("Product or operation.");
            string product=productCode==1?"WFAS_Tools":"PBCord";
            // Header + three bounded frames, maximum 192 MiB payload.
            byte[] loaderBytes=Frame(r,false),baselineBytes=Frame(r,mode==0),candidateBytes=Frame(r,false);
            if((mode==0)!=(baselineBytes.Length==0)||r.BaseStream.ReadByte()!=-1)
                throw new InvalidDataException("Baseline or trailing data.");
            var loader=HotContractPeGate.Read(loaderBytes);
            var baseline=baselineBytes.Length==0?null:HotContractPeGate.Read(baselineBytes);
            var candidate=HotContractPeGate.Read(candidateBytes);
            return Compare(product,mode,loader,baseline,candidate);
        }

        static string Compare(string product,byte mode,HotContractPeGate.Evidence loader,
            HotContractPeGate.Evidence? baseline,HotContractPeGate.Evidence candidate)
        {
            if(mode>2 || (mode==0)!=(baseline==null))throw new InvalidDataException("Invalid baseline.");
            string loaderName=product=="WFAS_Tools"?"VKiPT.Utilities":"PBCord.Loader";
            if(loader.Name!=loaderName || loader.Year!="2024" || loader.Version.Revision!=0 ||
                loader.Version<=new Version(0,0,0,0) ||
                !HotContractPolicy.Matches(product,loader.ContractSchema,loader.ContractProduct,loader.ContractRevision))
                throw new InvalidDataException("Loader identity.");
            if(baseline!=null)
                HotContractPeGate.CheckCoreEvidence(baseline,product,"2024",loader.ToolsContract,null,null);
            HotContractPeGate.CheckCoreEvidence(candidate,product,"2024",loader.ToolsContract,baseline,
                mode==1?baseline!.Version:null);
            // mode 2 is compatibility-only; actual rollback authorization belongs to the loader history.
            return "WFASPE1 OK "+loader.Digest+" "+(baseline?.Digest??"-")+" "+candidate.Digest+" "+candidate.Version.ToString(4);
        }

        static void Require(bool condition) { if(!condition)throw new InvalidOperationException("Fixture."); }
        static void Reject(Action action)
        {
            try{action();}catch(InvalidDataException){return;}catch(EndOfStreamException){return;}
            catch(BadImageFormatException){return;}
            throw new InvalidOperationException("Fixture accepted.");
        }

        static void SelfTest()
        {
            var bytes=File.ReadAllBytes(typeof(Program).Assembly.Location);
            var own=HotContractPeGate.Read(bytes);
            Require(own.Name=="WFAS.MetadataWorker"&&own.Year=="2024"&&own.Digest==HotContractPeGate.Digest(bytes));
            var loader=own with {Name="PBCord.Loader",ContractSchema="1",ContractProduct="PBCord",ContractRevision="2",Version=new Version(0,7,1,0)};
            var current=loader with {Name="PBCord",PbContract="2"};
            var candidate=current with {Version=new Version(0,7,2,0)};
            Require(Compare("PBCord",0,loader,null,current).StartsWith("WFASPE1 OK ",StringComparison.Ordinal));
            Require(Compare("PBCord",1,loader,current,candidate).EndsWith("0.7.2.0",StringComparison.Ordinal));
            Require(Compare("PBCord",2,loader,candidate,current).EndsWith("0.7.1.0",StringComparison.Ordinal));
            Reject(()=>Compare("PBCord",1,loader,candidate,current));
            Reject(()=>Compare("PBCord",1,loader,null,candidate));
            Reject(()=>Compare("PBCord",1,loader,current,candidate with {Year="2025"}));
            Reject(()=>Compare("PBCord",1,loader,current,candidate with {PbContract="3"}));
            Reject(()=>Compare("PBCord",1,loader,current,candidate with {References=Array.Empty<HotContractPeGate.Reference>()}));
            string fingerprint=HotContractPeGate.NormalizeContract("Revit=2024\n"+string.Join("\n",Enumerable.Range(0,10).Select(i=>"row"+i)));
            loader=loader with {Name="VKiPT.Utilities",ContractProduct="WFAS_Tools",ContractRevision="1",ToolsContract=fingerprint};
            current=loader with {Name="VKiPT.Utilities.Core",Version=new Version(4,5,12,0)};
            candidate=current with {Version=new Version(4,5,13,0)};
            Require(Compare("WFAS_Tools",1,loader,current,candidate).EndsWith("4.5.13.0",StringComparison.Ordinal));
            Reject(()=>Compare("WFAS_Tools",1,loader,current,candidate with {ToolsContract="other"}));
            Reject(()=>Compare("WFAS_Tools",1,loader with {ContractSchema=null},current,candidate));
            void TestFrame(int declared,byte[] payload,bool allowEmpty)
            {
                using(var mem=new MemoryStream())
                using(var writer=new BinaryWriter(mem,Encoding.UTF8,true))
                {
                    writer.Write(declared);writer.Write(payload);writer.Flush();mem.Position=0;
                    using(var reader=new BinaryReader(mem,Encoding.UTF8,true))Frame(reader,allowEmpty);
                }
            }
            TestFrame(0,new byte[0],true);
            Reject(()=>TestFrame(0,new byte[0],false));
            Reject(()=>TestFrame(-1,new byte[0],false));
            Reject(()=>TestFrame(HotContractPeGate.MaxDll+1,new byte[0],false));
            Reject(()=>TestFrame(4,new byte[1],false));
            using(var mem=new MemoryStream(new byte[]{1,2,3}))
            using(var reader=new BinaryReader(mem))Reject(()=>Evaluate(reader));
        }
    }
}
