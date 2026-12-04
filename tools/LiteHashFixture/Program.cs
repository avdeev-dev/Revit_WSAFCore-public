using System.Buffers.Binary;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

// Test-only fixture: change exactly an AssemblyRef.HashValue index in a real
// compiled image. Never execute or distribute the resulting DLL.
if(args.Length!=2)throw new ArgumentException("input-core output-fixture");
var original=File.ReadAllBytes(args[0]);
var changed=(byte[])original.Clone();
using var pe=new PEReader(new MemoryStream(original,false));
var md=pe.GetMetadataReader();
var handle=md.AssemblyReferences.First(h=>{
    var r=md.GetAssemblyReference(h);
    return r.HashValue.IsNil&&!r.PublicKeyOrToken.IsNil&&md.GetBlobBytes(r.PublicKeyOrToken).Length>0;
});
var reference=md.GetAssemblyReference(handle);
int blobWidth=md.GetHeapSize(HeapIndex.Blob)>ushort.MaxValue?4:2;
int rowSize=md.GetTableRowSize(TableIndex.AssemblyRef);
int row=MetadataTokens.GetRowNumber(handle);
int offset=checked(pe.PEHeaders.MetadataStartOffset+md.GetTableMetadataOffset(TableIndex.AssemblyRef)+
    (row-1)*rowSize+rowSize-blobWidth);
var field=changed.AsSpan(offset,blobWidth);
if(field.ToArray().Any(b=>b!=0))throw new InvalidDataException("Unexpected original hash field");
int blob=MetadataTokens.GetHeapOffset(reference.PublicKeyOrToken);
if(blobWidth==2)BinaryPrimitives.WriteUInt16LittleEndian(field,checked((ushort)blob));
else BinaryPrimitives.WriteInt32LittleEndian(field,blob);

using var verify=new PEReader(new MemoryStream(changed,false));
var next=verify.GetMetadataReader();
if(next.AssemblyReferences.Count!=md.AssemblyReferences.Count)throw new InvalidDataException("Reference count changed");
foreach(var h in md.AssemblyReferences)
{
    var a=md.GetAssemblyReference(h);var b=next.GetAssemblyReference(h);
    if(md.GetString(a.Name)!=next.GetString(b.Name)||a.Version!=b.Version||
        md.GetString(a.Culture)!=next.GetString(b.Culture)||a.Flags!=b.Flags||
        !md.GetBlobBytes(a.PublicKeyOrToken).SequenceEqual(next.GetBlobBytes(b.PublicKeyOrToken)))
        throw new InvalidDataException("Unexpected reference identity change");
    var expected=h==handle?md.GetBlobBytes(a.PublicKeyOrToken):md.GetBlobBytes(a.HashValue);
    if(!expected.SequenceEqual(next.GetBlobBytes(b.HashValue)))
        throw new InvalidDataException("Hash fixture not verified");
}
using(var output=new FileStream(args[1],FileMode.CreateNew,FileAccess.Write,FileShare.None))
    output.Write(changed);
Console.WriteLine("PASS: PEReader verified isolated AssemblyRef.HashValue change");
