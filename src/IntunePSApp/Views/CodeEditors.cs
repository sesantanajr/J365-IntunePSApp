using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;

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
            ed.SetResourceReference(Control.BackgroundProperty, "InputBg");
            ed.SetResourceReference(Control.ForegroundProperty, "Ink");
            ed.SetResourceReference(TextEditor.LineNumbersForegroundProperty, "Muted");
            ed.SetResourceReference(Control.BorderBrushProperty, "Line");
            ed.BorderThickness = new Thickness(1);
            void Paint() => ed.SyntaxHighlighting = PowerShell(ThemeManager.IsDark);
            Paint();
            // Windows may change to the dark theme while a script is open.
            ed.Loaded += (s, e) => { ThemeManager.Changed -= Paint; ThemeManager.Changed += Paint; Paint(); };
            ed.Unloaded += (s, e) => ThemeManager.Changed -= Paint;
            return ed;
        }

        /// <summary>Colour of each kind of text (light, dark): all of them can be read on the background of the editor (4.5:1 or more).</summary>
        private static readonly Dictionary<string, (string Light, string Dark)> Colours = new Dictionary<string, (string, string)>
        {
            ["Comment"] = ("#1B7A33", "#7FBF8E"), ["String"] = ("#A31515", "#E3A182"), ["Char"] = ("#A31515", "#E3A182"),
            ["NumberLiteral"] = ("#0B6B4F", "#B5CEA8"), ["Keywords"] = ("#1F4FD6", "#7FB0FF"), ["Variable"] = ("#0B5C8A", "#9CDCFE"),
            ["ExceptionKeywords"] = ("#0F6E6E", "#4EC9B0"), ["GotoKeywords"] = ("#7A2FA8", "#D59BD3"), ["ReferenceTypes"] = ("#B3261E", "#F48771"),
            ["Command"] = ("#7A4B00", "#DCDCAA"), ["Operators"] = ("#6B2FB3", "#C8A8FF")
        };

        private static readonly Dictionary<bool, IHighlightingDefinition> Definitions = new Dictionary<bool, IHighlightingDefinition>();

        /// <summary>The definition that comes with the editor, with the colours of a theme.</summary>
        internal static IHighlightingDefinition PowerShell(bool dark)
        {
            if (Definitions.TryGetValue(dark, out var ready)) return ready;
            try
            {
                using var resource = typeof(TextEditor).Assembly.GetManifestResourceStream("ICSharpCode.AvalonEdit.Highlighting.Resources.PowerShell.xshd");
                using var reader = new StreamReader(resource);
                // It takes the backslash for an escape, as in C#: "C:\Tools\" did not end at its last quote, and the rest of
                // the script was coloured as text. The escape of PowerShell is the backtick.
                string xshd = reader.ReadToEnd().Replace("<Span begin=\"\\\\\" end=\".\"/>", "<Span begin=\"`\" end=\".\"/>");
                using var xml = XmlReader.Create(new StringReader(xshd));
                var definition = HighlightingLoader.Load(xml, HighlightingManager.Instance);
                foreach (var c in definition.NamedHighlightingColors)
                    if (Colours.TryGetValue(c.Name, out var pair)) c.Foreground = new SimpleHighlightingBrush((Color)ColorConverter.ConvertFromString(dark ? pair.Dark : pair.Light));
                return Definitions[dark] = definition;
            }
            // A viewer without colours is still a viewer.
            catch (Exception ex) { Core.Log.Warn(ex.Message); return Definitions[dark] = null; }
        }
    }
}
