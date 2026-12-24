using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using J365.IntunePSApp.Core;
using J365.IntunePSApp.Localization;
using J365.IntunePSApp.Views;
using Xunit;

namespace J365.IntunePSApp.Tests
{
    public class AccessibilityTests
    {
        [Fact]
        public void Home_cards_and_package_filter_expose_localized_automation_names()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                string originalLanguage = Loc.Instance.Language;
                var app = new App();
                try
                {
                    app.InitializeComponent();
                    Loc.Instance.SetLanguage(Loc.EnglishCode);
                    var home = new HomeView();
                    var packages = new PackagesView();
                    var logoStyle = (Style)home.FindResource("LogoLink");
                    var focusSetter = Assert.Single(logoStyle.Setters.OfType<Setter>(), setter => setter.Property == Control.FocusVisualStyleProperty);
                    Assert.Same(home.FindResource("KeyboardFocusVisual"), focusSetter.Value);
                    var main = new MainWindow();
                    var busyTitle = (TextBlock)main.FindName("BusyTitle");
                    var busyOverlay = (Grid)main.FindName("BusyOverlay");
                    busyTitle.Text = "Working";
                    Assert.True(busyTitle.Focusable);
                    Assert.Equal("Working", FrameworkElementAutomationPeer.CreatePeerForElement(busyTitle).GetName());
                    Assert.Equal(KeyboardNavigationMode.Cycle, KeyboardNavigation.GetTabNavigation(busyOverlay));
                    var results = (ListBox)main.Catalog.FindName("Results");
                    var available = new CatalogInstaller { Type = "msi" };
                    var gone = new CatalogInstaller { Type = "msi", Gone = "404" };
                    var catalogApp = new CatalogApp { Id = "Test.App", Name = "Test app", Installers = new List<CatalogInstaller> { available, gone } };
                    results.Items.Add(catalogApp);
                    results.SelectedItem = catalogApp;
                    ((ListBox)main.Catalog.FindName("DInstallers")).SelectedItem = gone;
                    var host = new Window { Content = main.Catalog, Width = 900, Height = 700, ShowInTaskbar = false };
                    host.Show();
                    host.Activate();
                    host.UpdateLayout();
                    var checkbox = VisualDescendants(results).OfType<CheckBox>().Single();
                    Assert.True(checkbox.Focus());
                    Assert.Same(checkbox, Keyboard.FocusedElement);
                    var source = PresentationSource.FromVisual(checkbox);
                    var space = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Space) { RoutedEvent = Keyboard.KeyDownEvent };
                    results.RaiseEvent(space);
                    Assert.False(space.Handled);
                    Assert.False(catalogApp.IsQueued);
                    var enter = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent };
                    checkbox.RaiseEvent(enter);
                    Assert.True(enter.Handled);
                    Assert.Single(((Panel)main.FindName("ToastHost")).Children);
                    host.Close();
                    var cards = (UniformGrid)home.FindName("Stats");
                    Assert.Equal(4, cards.Children.Count);
                    var catalogButton = Assert.IsType<Button>(cards.Children[0]);
                    Assert.True(catalogButton.Focusable);
                    Assert.Equal(AutomationControlType.Button, FrameworkElementAutomationPeer.CreatePeerForElement(catalogButton).GetAutomationControlType());
                    Assert.Equal(Loc.T("Home_StatApps"), FrameworkElementAutomationPeer.CreatePeerForElement(catalogButton).GetName());
                    var filter = (TextBox)packages.FindName("Filter");
                    var peer = FrameworkElementAutomationPeer.CreatePeerForElement(filter);
                    Assert.Equal(Loc.T("Packages_FilterHint"), peer.GetName());
                    var dialog = new MessageDialog("Important message", MessageKind.Info, "OK", null);
                    var body = ((DockPanel)dialog.Content).Children.OfType<TextBox>().Single();
                    Assert.True(body.IsTabStop);
                    var bodyPeer = FrameworkElementAutomationPeer.CreatePeerForElement(body);
                    var value = Assert.IsAssignableFrom<IValueProvider>(bodyPeer.GetPattern(PatternInterface.Value));
                    Assert.True(value.IsReadOnly);
                    Assert.Equal("Important message", value.Value);
                    var action = ActionCatalog.Get("Wait");
                    var actionDialog = new ActionEditorWindow(null, action.Type, "", new List<string>());
                    foreach (var field in action.Fields)
                    {
                        var input = Descendants(actionDialog).OfType<FrameworkElement>()
                            .Single(element => AutomationProperties.GetName(element) == field.Label);
                        Assert.Equal(field.Required, AutomationProperties.GetIsRequiredForForm(input));
                    }

                    Loc.Instance.SetLanguage(Loc.PortugueseCode);
                    Assert.Equal(Loc.T("Home_StatApps"), FrameworkElementAutomationPeer.CreatePeerForElement(catalogButton).GetName());
                    Assert.Equal(Loc.T("Packages_FilterHint"), peer.GetName());
                }
                catch (Exception ex) { failure = ex; }
                finally
                {
                    Loc.Instance.SetLanguage(originalLanguage);
                    app.Shutdown();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var descendant in Descendants(child)) yield return descendant;
            }
        }

        private static IEnumerable<DependencyObject> VisualDescendants(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                yield return child;
                foreach (var descendant in VisualDescendants(child)) yield return descendant;
            }
        }
    }
}
