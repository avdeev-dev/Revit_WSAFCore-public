using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace WFAS.Revit
{
    // Call only in a valid Revit API context on the owning UI thread.
    // These are precondition checks, not permission to start an API transaction.
    public static class CheckContext
    {
        public static bool IsCurrent(UIApplication app, Document document, View original)
        {
            if (!IsUsableView(document, original)) return false;
            var active = app?.ActiveUIDocument;
            if (active == null || !object.Equals(active.Document, document)) return false;
            var view = active.ActiveView;
            return IsUsableView(document, view) && object.Equals(view.Id, original.Id);
        }

        public static bool CanWrite(Document document) =>
            document != null && document.IsValidObject && !document.IsReadOnly && !document.IsModifiable;

        public static bool IsUsableView(Document document, View view) =>
            document != null && document.IsValidObject && view != null && view.IsValidObject &&
            !view.IsTemplate && object.Equals(view.Document, document);
    }
}
