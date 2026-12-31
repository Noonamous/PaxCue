using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PresenterStudio;

public partial class MainWindow {
 // The two galleries share a browsing area and a preview of the operator's
 // actual slide. A short window can scroll the controls independently of Apply.
 static void GalleryDetails(DockPanel root, StackPanel side, StackPanel use) {
  var content = new DockPanel();
  var frame = new Border {
   Background = Ui.Panel, Child = content, Width = 376, CornerRadius = new CornerRadius(16),
   VerticalAlignment = VerticalAlignment.Top,
   Padding = new Thickness(16), Margin = new Thickness(14, 0, 0, 0)
  };
  DockPanel.SetDock(frame, Dock.Right);
  root.Children.Add(frame);
  use.Margin = new Thickness(0, 12, 0, 0);
  DockPanel.SetDock(use, Dock.Bottom);
  content.Children.Add(use);
  content.Children.Add(new ScrollViewer {
   Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
  });
  root.SizeChanged += (_, _) => frame.Width = Math.Clamp(Math.Round(root.ActualWidth * .34), 320, 424);
 }

 TextBox GallerySearch(Window window, DockPanel parent, string label) {
  var search = new TextBox();
  var field = FilterBox(search, label, label);
  field.Margin = new Thickness(0, 0, 12, 0);
  field.VerticalAlignment = VerticalAlignment.Center;
  parent.Children.Add(field);
  window.PreviewKeyDown += (_, e) => {
   if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) {
    search.Focus();
    search.SelectAll();
    e.Handled = true;
   } else if (e.Key == Key.Escape && search.IsKeyboardFocusWithin && search.Text.Length > 0) {
    search.Clear();
    e.Handled = true;
   }
  };
  return search;
 }

 static bool GalleryMatch(TextBox search, params string?[] fields) {
  var words = search.Text.Trim();
  return words.Length == 0 || fields.Any(value => value?.Contains(words, StringComparison.CurrentCultureIgnoreCase) == true);
 }

 FrameworkElement NoGalleryResults(TextBox search) {
  var pane = new StackPanel { Margin = new Thickness(4, 18, 12, 20) };
  var note = Ui.Words("No matches", 18, Ui.Text, true);
  LiveRegions.Region(note);
  pane.Children.Add(note);
  var clear = Mini("Clear filter", () => { search.Clear(); search.Focus(); });
  clear.HorizontalAlignment = HorizontalAlignment.Left;
  clear.Margin = new Thickness(0, 10, 0, 0);
  pane.Children.Add(clear);
  return pane;
 }

 static void ThemeSwatch(DockPanel row, TextBox code, string label, ResourceDictionary resources) {
  var chip = new Border {
   Width = 20, Height = 20, CornerRadius = new CornerRadius(5),
   BorderBrush = Ui.Edge, BorderThickness = new Thickness(1)
  };
  var button = Ui.Named(new Button {
   Content = chip, Width = 32, Height = 32, Padding = new Thickness(0),
   Background = Ui.Clear, BorderBrush = Ui.Clear, Margin = new Thickness(4, 0, 0, 0)
  }, T("Choose color") + ", " + T(label));
  void refresh() => chip.Background = ColorPicker.Parse(code.Text) is Color c ? new SolidColorBrush(c) : Ui.Clear;
  refresh();
  code.TextChanged += (_, _) => refresh();
  button.Click += (_, _) => ColorPicker.Open(button,
   ColorPicker.Parse(code.Text) == null ? "#FFFFFF" : code.Text, resources,
   value => code.Text = value, () => button.Focus());
  DockPanel.SetDock(button, Dock.Right);
  row.Children.Add(button);
 }
}
