using System.Windows;
using WFAS.UI;
namespace WFAS.IntegrationSmoke
{
    // Compile-only probe: run only on an STA UI thread if used interactively.
    internal static class Probe
    {
        internal static FrameworkElement Create(bool dark)
        {
            var p=PanePalette.Make(dark);
            var workspace=new FluentDialogWorkspace("WFAS","Source import",p);
            workspace.AddPage("Test",new FluentInlineSelector(p));
            return workspace;
        }
    }
}
