using System;
using System.Linq;
using WFAS.Update;
static class Program
{
    static int count;
    static string H(char c)=>new string(c,64);
    static ReleaseIdentity R(int version,char archive='a',char loader='b',char core='c',char dep='d',char boot='e',
        string product="WFAS_Tools",int year=2024,Channel channel=Channel.Alpha,int contract=1)
        =>new ReleaseIdentity(product,year,new Version(1,0,version),channel,H(archive),H(loader),H(core),H(dep),H(boot),contract);
    static void Check(bool yes,string label){if(!yes)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
    static void Reject(Action a,string label){try{a();}catch(ArgumentException){Check(true,label);return;}catch(InvalidOperationException){Check(true,label);return;}throw new Exception(label);}
    static UpdateKind K(ReleaseIdentity a,ReleaseIdentity b,bool verified=true,bool metadata=true,Channel channel=Channel.Alpha)
        =>UpdatePolicy.Evaluate(a,b,channel,verified,metadata);
    static int Main(string[] args)
    {
        if(args.Length==3&&args[0]=="--bootstrap-child")return BootstrapTests.Child(args[1],args[2]);
        if(args.Length==3&&args[0]=="--unified-bootstrap-child")return UnifiedBootstrapTests.Child(args[1],args[2]);
        var old=R(1);var current=R(2,'f',core:'1');var next=R(3,'2',core:'3');var future=R(4,'4',core:'5');
        Check(K(current,next)==UpdateKind.Hot,"compatible core");
        Check(K(current,R(3,'2',loader:'0'))==UpdateKind.NextStart,"loader changed");
        Check(K(current,R(3,'2',dep:'0'))==UpdateKind.NextStart,"dependency changed");
        Check(K(current,R(3,'2',contract:2))==UpdateKind.NextStart,"contract changed");
        Check(K(current,R(3,'2',boot:'0'))==UpdateKind.MigrationRequired,"bootstrap changed");
        Check(K(current,next,metadata:false)==UpdateKind.NextStart,"not metadata compatible");
        Check(K(current,next,verified:false)==UpdateKind.Reject,"not verified");
        Check(K(current,R(3,'2',channel:Channel.Stable))==UpdateKind.Reject,"wrong channel");
        Check(K(current,R(3,'2',year:2025))==UpdateKind.Reject,"wrong year");
        Check(K(current,R(3,'2',product:"PBCord"))==UpdateKind.Reject,"wrong product");
        Check(K(current,old)==UpdateKind.Reject,"downgrade not automatic");
        Check(K(current,current)==UpdateKind.None,"same release");
        Check(K(current,R(2,'2'))==UpdateKind.Reject,"same version altered");
        Check(K(R(1,product:"WFAS_Calculations"),R(2,'2',core:'3',product:"WFAS_Calculations"))==UpdateKind.NextStart,"calculations full-only");
        var calcA=R(1,product:"WFAS_Calculations",contract:2);
        var calcB=R(2,'2',core:'3',product:"WFAS_Calculations",contract:2);
        Check(K(calcA,calcB)==UpdateKind.Hot,"calculations reviewed hot contract 2");
        Check(K(calcA,calcB,metadata:false)==UpdateKind.NextStart,"calculations metadata failure requires restart");
        Check(K(calcA,R(2,'2',core:'3',product:"WFAS_Calculations",contract:3))==UpdateKind.NextStart,"calculations contract change requires restart");
        var calcTrial=new VersionState(calcA).Stage(calcB,Channel.Alpha,true,true).BeginTrial(calcB,Channel.Alpha,true,true,false,true).Confirm(calcB);
        Check(calcTrial.Rollback(calcA,true,false,true).Active.Equals(calcA),"calculations contract 2 accepted hot rollback");
        Reject(()=>R(2,archive:'z'),"invalid digest");
        Reject(()=>new VersionState(current,pending:next),"pending mode required");
        var initial=new VersionState(current,old);
        var sameStable=R(2,'f',core:'1',channel:Channel.Stable);
        Check(current.Key!=sameStable.Key,"identical archive bytes separated by channel");
        var equalSwitch=initial.StageChannelSwitch(sameStable,true,true);
        Check(equalSwitch.PendingKind==UpdateKind.ChannelSwitch&&equalSwitch.Pending.Equals(sameStable),"same version and bytes explicit channel switch");
        Check(StateCodec.Decode(StateCodec.Encode(equalSwitch)).Pending.Equals(sameStable),"mixed state codec preserves channel identity");

        Reject(()=>new VersionState(current,R(1,channel:Channel.Stable)),"mixed channel history denied");
        Check(K(current,R(3,'2',channel:Channel.Stable),channel:Channel.Stable)==UpdateKind.Reject,"channel change requires migration");
        var staged=initial.Stage(next,Channel.Alpha,true,true);
        Check(staged.PendingKind==UpdateKind.Hot&&staged.ProtectedKeys().Count()==3,"staged state");
        Check(ReferenceEquals(staged,staged.Stage(next,Channel.Alpha,true,true)),"duplicate stage idempotent");
        Reject(()=>staged.Stage(future,Channel.Alpha,true,true),"pending overwrite denied");
        Reject(()=>staged.BeginTrial(next,Channel.Alpha,true,true,false,false),"idle required");
        Reject(()=>staged.BeginTrial(next,Channel.Alpha,true,false,false,true),"revalidation requires next startup");
        Reject(()=>staged.BeginTrial(next,Channel.Stable,true,true,true,true),"channel revalidation");
        Reject(()=>staged.BeginTrial(future,Channel.Alpha,true,true,true,true),"wrong candidate");
        var deferred=staged.DeferHot(next);
        Check(deferred.PendingKind==UpdateKind.NextStart&&deferred.Active.Equals(current)&&deferred.Pending.Equals(next),"hot revalidation defers exact candidate");
        Reject(()=>staged.DeferHot(future),"defer wrong package denied");
        Reject(()=>deferred.BeginTrial(next,Channel.Alpha,true,true,false,true),"deferred candidate cannot hot activate");
        Check(deferred.BeginTrial(next,Channel.Alpha,true,false,true,false).Trial.Equals(next),"deferred candidate allowed at startup");
        var denied=staged.RejectPending(next);
        Check(denied.Pending==null&&denied.Active.Equals(current)&&denied.BlockedKeys.Contains(next.Key),"corrupt pending quarantined");
        Reject(()=>staged.RejectPending(future),"cannot quarantine wrong pending");
        Reject(()=>denied.Stage(next,Channel.Alpha,true,true),"rejected pending cannot repeat");
        var trial=staged.BeginTrial(next,Channel.Alpha,true,true,false,true);
        Check(trial.Active.Equals(current)&&trial.Trial.Equals(next),"trial does not replace accepted active");
        Reject(()=>trial.Confirm(future),"wrong acknowledgement");
        var failed=trial.RecoverInterruptedTrial();
        Check(failed.Active.Equals(current)&&failed.BlockedKeys.Contains(next.Key),"interrupted trial recovers");
        Reject(()=>failed.Stage(next,Channel.Alpha,true,true),"failed package not retried");
        var failedAgain=failed.Stage(future,Channel.Alpha,true,true).BeginTrial(future,Channel.Alpha,true,true,true,false).RecoverInterruptedTrial();
        Check(failedAgain.BlockedKeys.Count==2,"blocked identities retained");
        var accepted=trial.Confirm(next);
        Check(accepted.Active.Equals(next)&&accepted.Previous.Equals(current)&&accepted.Pending==null,"confirm rotates");
        Check(accepted.Rollback(current,true,false,true).Active.Equals(current),"accepted rollback");
        var rolled=accepted.Rollback(current,true,false,true);
        Reject(()=>rolled.Stage(next,Channel.Alpha,true,true),"automatic reinstall of rolled back version denied");
        Reject(()=>rolled.Stage(R(3,'4',core:'5'),Channel.Alpha,true,true),"same rolled back version with changed digest denied");
        Reject(()=>accepted.Rollback(old,true,true,true),"unaccepted rollback");
        var full=initial.Stage(R(3,'2',loader:'0'),Channel.Alpha,true,true);
        Reject(()=>full.BeginTrial(full.Pending,Channel.Alpha,true,true,false,true),"full not in running session");
        var fullAccepted=full.BeginTrial(full.Pending,Channel.Alpha,true,true,true,false).Confirm(full.Pending);
        Reject(()=>fullAccepted.Rollback(current,true,false,true),"loader rollback needs restart");
        Check(fullAccepted.Rollback(current,true,true,false).Active.Equals(current),"full rollback at start");
        long mb=1024L*1024;
        var inventory=new[]{new StoredVersion(old.Key,20*mb,true,false),new StoredVersion(current.Key,30*mb,true,false),
            new StoredVersion(next.Key,30*mb,true,false),new StoredVersion(future.Key,10*mb,true,true),
            new StoredVersion(R(5).Key,2*mb,false,false)};
        var cleanup=StoragePolicy.Plan(accepted,inventory,true);
        Check(cleanup.DeleteKeys.SequenceEqual(new[]{old.Key}),"delete obsolete owned unused version only");
        Check(cleanup.OverSoftLimit&&cleanup.RetainedBytes==72*mb,"soft limit protects accepted versions");
        Check(StoragePolicy.Plan(staged,inventory,true).DeleteKeys.Count==0,"protect pending and previous");
        Check(StoragePolicy.Plan(accepted,inventory,false).DeleteKeys.Count==0,"no lease no deletion");
        Check(StoragePolicy.Plan(accepted,inventory.Where(x=>x.Key!=current.Key),true).DeleteKeys.Count==0,"missing protected inventory blocks cleanup");
        Reject(()=>StoragePolicy.Plan(accepted,inventory.Concat(inventory),true),"duplicate inventory");
        Reject(()=>new StoredVersion("../unsafe",1,true,false),"unsafe directory key");
        Console.WriteLine("PASS "+count+" assertions; pure policy only, not runtime Revit acceptance.");
        UnifiedPolicyTests.Run();
        PackageTests.Run();
        StorageTests.Run();
        UnifiedStorageTests.Run();
        BootstrapTests.Run();
        UnifiedBootstrapTests.Run();
        UnifiedLoaderHostTests.Run();
        UnifiedTransportTests.Run().GetAwaiter().GetResult();
        UnifiedFolderPublisherTests.Run();
        GitHubTests.Run().GetAwaiter().GetResult();
        FolderTests.Run().GetAwaiter().GetResult();
        CatalogTests.Run().GetAwaiter().GetResult();
        if(args.Length!=3)throw new ArgumentException("Producer and metadata fixture folders/year required");
        ProducerTests.Run(args[0]);
        UnifiedReleaseTests.Run(args[0]);
        MetadataTests.Run(args[1],int.Parse(args[2],System.Globalization.CultureInfo.InvariantCulture));
        return 0;
    }
}
