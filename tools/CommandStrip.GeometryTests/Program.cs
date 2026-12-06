using System;
using WFAS.CommandStrip;
internal static class Program
{
    private static void Expect(string name,bool expected,bool actual)
    {
        if(expected!=actual)throw new Exception(name+" expected "+expected+" got "+actual);
        Console.WriteLine("PASS "+name);
    }
    private static bool Check(double bottom=359,double tabs=304,double document=361,double host=361,int nativeTop=361,int nativeRight=2055,int nativeBottom=1515,double left=0,double right=2058,double top=304)
        =>GeometryGuard.IsSeparated(left,top,right,bottom,tabs,document,host,2,nativeTop,nativeRight,nativeBottom);
    private static void Main()
    {
        Expect("compact observed strip with separated host",true,Check());
        Expect("minimal",true,Check(bottom:336,document:338,host:338,nativeTop:338));
        Expect("standard",true,Check(bottom:379,document:381,host:381,nativeTop:381));
        Expect("native overlap",false,Check(nativeTop:350));
        Expect("WPF document overlap",false,Check(document:350));
        Expect("WPF host overlap",false,Check(host:350));
        Expect("tab overlap",false,Check(tabs:310));
        Expect("invalid native rectangle",false,Check(nativeRight:2));
        Expect("disjoint horizontal bounds",false,Check(left:2100,right:2200));
        Expect("two pixel tolerance",true,Check(nativeTop:357));
        Expect("three pixel overlap",false,Check(nativeTop:356));
        Expect("invalid strip rectangle",false,Check(bottom:304));
        Console.WriteLine("12/12 geometry assertions; no Revit runtime test");
    }
}
