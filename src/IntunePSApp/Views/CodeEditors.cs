using System.Windows;
using System.Windows.Controls;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;

namespace J365.IntunePSApp.Views
{
    /// <summary>Creates a PowerShell editor (AvalonEdit, highlighted, line numbers) in the colours of the active theme.</summary>
    internal static class CodeEditors
    {
        public static TextEditor CreatePowerShellEditor(string text, bool isReadOnly, double minHeight = 200)
        {
            var ed = new TextEditor
            {
                Text = text ?? "",
                IsReadOnly = isReadOnly,
                FontFamily = Ui.Font("MonoFont"),
                FontSize = 12.5,
                ShowLineNumbers = true,
                WordWrap = false,
                MinHeight = minHeight,
                Padding = new Thickness(8),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            ed.SetResourceReference(Control.BackgroundProperty, "Surface");
            ed.SetResourceReference(Control.ForegroundProperty, "Ink");
            ed.SetResourceReference(Control.BorderBrushProperty, "Line");
            ed.BorderThickness = new Thickness(1);
            try { ed.SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("PowerShell"); } catch { }
            return ed;
        }
    }
}
