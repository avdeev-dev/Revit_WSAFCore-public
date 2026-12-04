using System;
using System.IO;
using System.Linq;
using WFAS.Update;
static class ProducerTests
{
    public static void Run(string folder)
    {
        string stem="WFAS_Tools-v2.0.2-Revit2024";
        var descriptor=ReleaseDescriptor.Decode(File.ReadAllBytes(Path.Combine(folder,stem+"-release.txt")));
        var id=descriptor.Identity;
        if(id.Product!="WFAS_Tools"||id.RevitYear!=2024||id.Channel!=Channel.Alpha||
            id.Version!=new Version(2,0,2)||descriptor.Tag!="v2.0.2-alpha"||descriptor.Commit!=new string('a',40))
            throw new Exception("Producer descriptor mismatch");
        var layout=PackageTests.L();
        var package=PackageVerifier.Verify(File.ReadAllBytes(Path.Combine(folder,stem+".zip")),id,layout);
        if(package.Paths.Count!=5||!package.CopyFile(layout.CorePath).SequenceEqual(new byte[]{0x4d,0x5a,2}))
            throw new Exception("Producer ZIP mismatch");
        Console.WriteLine("PASS 2 producer-to-C# interoperability assertions (synthetic fixture)");
    }
}
