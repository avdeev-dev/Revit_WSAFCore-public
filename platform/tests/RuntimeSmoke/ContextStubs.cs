// Test doubles only: exercise guard branching, not actual Revit API semantics.
namespace Autodesk.Revit.DB
{
    public sealed class Document
    {
        public bool IsValidObject { get; set; } = true;
        public bool IsReadOnly { get; set; }
        public bool IsModifiable { get; set; }
    }
    public sealed class View
    {
        public bool IsValidObject { get; set; } = true;
        public bool IsTemplate { get; set; }
        public Document Document { get; set; }
        public long Id { get; set; }
    }
}
namespace Autodesk.Revit.UI
{
    public sealed class UIDocument
    {
        public Autodesk.Revit.DB.Document Document { get; set; }
        public Autodesk.Revit.DB.View ActiveView { get; set; }
    }
    public sealed class UIApplication
    {
        public UIDocument ActiveUIDocument { get; set; }
    }
}
