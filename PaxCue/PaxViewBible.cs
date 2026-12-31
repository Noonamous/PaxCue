using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow {
 sealed partial class BibleMode {
  // Translation and slide settings scroll independently. The search field, transport
  // and live monitor stay available even when three translations share a slide.
  void InstallView(DockPanel body) {
   optionBar.Width = 212;
   optionBar.Margin = new Thickness(12, 12, 0, 12);
   optionBar.Background = Ui.Panel;
   optionBar.CornerRadius = new CornerRadius(14);
   DockPanel.SetDock(optionBar, Dock.Left);
   body.Children.Add(optionBar);
   body.SizeChanged += (_, e) => {
    if (e.WidthChanged) optionBar.Width = Math.Clamp(Math.Round(e.NewSize.Width * .22), 190, 242);
   };
   var settings = new StackPanel { Margin = new Thickness(14, 14, 14, 8) };
   optionBar.Child = new ScrollViewer {
    Content = settings, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
   };
   void field(StackPanel group, string name, ComboBox input, bool showLabel = true) {
    if (showLabel) {
     var label = Ui.Words(name, 12, Ui.Soft);
     label.Margin = new Thickness(0, 0, 0, 5);
     group.Children.Add(label);
     AutomationProperties.SetLabeledBy(input, label);
    }
    AutomationProperties.SetName(input, T(name));
    input.Margin = new Thickness(0, 0, 0, 12);
    input.MinHeight = 32;
    group.Children.Add(input);
   }
   field(settings, "Translation", pick[0]);
   field(settings, "Book", book);
   settings.Children.Add(extras);
   var also = Ui.Words("Also show", 12, Ui.Soft);
   also.Margin = new Thickness(0, 0, 0, 5);
   extras.Children.Add(also);
   for (int i = 1; i < pick.Length; i++) {
    field(extras, i == 1 ? "Second translation" : "Third translation", pick[i], false);
    pick[i].ToolTip = T("Show another translation on the same slide");
   }
   AutomationProperties.SetName(extras, T("Alternate translations"));
   settings.Children.Add(new Border { Background = Ui.Line, Height = 1, Margin = new Thickness(0, 3, 0, 12) });
   var slideHeading = Ui.Words("Slides", 16, Ui.Text, true);
   slideHeading.Margin = new Thickness(0, 0, 0, 12);
   settings.Children.Add(slideHeading);
   void option(string label, object[] items, int at, Action<int> set) {
    var input = new ComboBox { ItemsSource = items, SelectedIndex = at };
    input.SelectionChanged += (_, _) => {
     if (filling || input.SelectedIndex < 0) return;
     set(input.SelectedIndex);
     Remember();
     Draw();
    };
    field(settings, label, input);
   }
   option("Verses per slide", Enumerable.Range(1, 12).Cast<object>().ToArray(), style.VersesPerSlide - 1,
    i => style = style with { VersesPerSlide = i + 1 });
   var themes = (m.doc.Themes ?? []).Select(t => t.Name).ToArray();
   if (themes.Length > 0)
    option("Theme", [T("Plain"), ..themes], Math.Max(0, Array.IndexOf(themes, style.Theme) + 1),
     i => style = style with { Theme = i == 0 ? "" : themes[i - 1] });
   void check(string label, bool on, Func<bool, BibleStyle> set) {
    var box = new CheckBox {
     Content = new TextBlock { Text = T(label), TextWrapping = TextWrapping.Wrap },
     IsChecked = on, MinHeight = 29, VerticalContentAlignment = VerticalAlignment.Center,
     Margin = new Thickness(0, 0, 0, 2)
    };
    AutomationProperties.SetName(box, T(label));
    box.Click += (_, _) => { style = set(box.IsChecked == true); Remember(); Draw(); };
    settings.Children.Add(box);
   }
   check("Verse numbers", style.Numbers, on => style with { Numbers = on });
   check("Reference", style.Reference, on => style with { Reference = on });
   check("Translation name", style.VersionName, on => style with { VersionName = on });

   var search = new DockPanel();
   findBar.Margin = new Thickness(16, 14, 12, 0);
   findBar.Child = search;
   DockPanel.SetDock(findBar, Dock.Top);
   body.Children.Add(findBar);
   var actions = new StackPanel { Orientation = Orientation.Horizontal };
   DockPanel.SetDock(actions, Dock.Right);
   search.Children.Add(actions);
   var go = Primary(m.Mini("Find", Find));
   go.MinWidth = 66;
   go.Margin = new Thickness(8, 0, 6, 0);
   actions.Children.Add(go);
   foreach (var button in new[] { back, ahead }) {
    button.Width = 32;
    actions.Children.Add(button);
   }
   var filter = m.FilterBox(Query, "Passage or words", "Passage or words");
   Query.MinHeight = 36;
   Query.FontSize = 15;
   Query.ToolTip = T("John 3:16-18, or words to search for");
   AutomationProperties.SetAcceleratorKey(Query, "Ctrl+F");
   AutomationProperties.SetHelpText(Query, T("John 3:16-18, or words to search for"));
   search.Children.Add(filter);

   results.Content = content;
   results.Focusable = false;
   results.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
   results.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
   results.Margin = new Thickness(16, 0, 0, 12);
   body.Children.Add(results);
   cards.SizeChanged += (_, e) => { if (e.WidthChanged) FitSlides(); };
   cards.HorizontalAlignment = HorizontalAlignment.Stretch;
   AutomationProperties.SetName(cards, T("Audience slides"));
   found.Margin = new Thickness(0, 0, 12, 0);
  }

  void FitSlides() {
   var available = cards.ActualWidth;
   if (available < 1 || cards.Children.Count == 0) return;
   // Multiple translations split the available text height. Give those
   // slides the whole narrow column when two-up text would be hard to read.
   var multiple = Used().Length > 1;
   var columns = multiple && available < 590 ? 1
    : Math.Clamp((int)Math.Round(available / (multiple ? 362 : 312)), available >= 436 ? 2 : 1, 6);
   var width = Math.Max(1, Math.Min(524, Math.Floor(available / Math.Min(columns, cards.Children.Count)) - 12));
   foreach (var card in Cards) {
    card.Width = width;
    card.Height = Math.Round(Math.Max(0, width - 4) * 9 / 16) + 24;
   }
  }

  void ResultTitle(string name, int count, bool slides = false) {
   var line = new DockPanel { Margin = new Thickness(0, 15, 12, 12) };
   if (count > 0) {
    var amount = Ui.Words("", 13, Ui.Soft);
    amount.Text = slides ? count + " " + T(count == 1 ? "slide" : "slides") : count.ToString();
    DockPanel.SetDock(amount, Dock.Right);
    line.Children.Add(amount);
   }
   var label = Ui.Words("", 18, Ui.Text, true);
   label.Text = name;
   label.ToolTip = name;
   label.Margin = new Thickness(0, 0, 12, 0);
   line.Children.Add(label);
   content.Children.Add(line);
  }

  void ImportPrompt(string? error) {
   var prompt = new StackPanel {
    MaxWidth = 456, VerticalAlignment = VerticalAlignment.Center,
    HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(16, 24, 28, 24)
   };
   var slot = new Grid();
   slot.Children.Add(prompt);
   // Let a short window scroll the entire prompt without moving the live controls.
   slot.SetBinding(FrameworkElement.MinHeightProperty,
    new System.Windows.Data.Binding("ViewportHeight") { Source = results });
   content.Children.Add(slot);
   var glyph = Ui.Glyph("\uE82D", 34, Ui.Sky);
   glyph.HorizontalAlignment = HorizontalAlignment.Left;
   prompt.Children.Add(glyph);
   var title = Ui.Words("Prepare Bible slides", 24, Ui.Text, true);
   title.Margin = new Thickness(0, 14, 0, 8);
   prompt.Children.Add(title);
   var intro = Note("Import a translation you have permission to display. Search for a passage, preview the slides and add them to a service.");
   intro.FontSize = 15;
   intro.Foreground = Ui.Text;
   intro.LineHeight = 23;
   prompt.Children.Add(intro);
   if (!string.IsNullOrEmpty(error)) {
    var warning = Note(error);
    warning.Foreground = Ui.Bad;
    prompt.Children.Add(warning);
   }
   var button = Primary(m.Btn("Import a translation\u2026", Import));
   button.HorizontalAlignment = HorizontalAlignment.Left;
   button.Padding = new Thickness(17, 8, 17, 8);
   button.Margin = new Thickness(0, 11, 0, 10);
   button.ToolTip = "Zefania, OSIS, OpenSong, USFM, USX, TSV, ZIP";
   prompt.Children.Add(Ui.Round(button));
   prompt.Children.Add(Note("Zefania, OSIS, OpenSong, USFM, USX, TSV, ZIP"));
  }

  void SearchPrompt(BibleVersion source) {
   var help = new StackPanel { Margin = new Thickness(0, 20, 14, 0) };
   help.Children.Add(Ui.Words("Find a passage", 19, Ui.Text, true));
   var hint = Note("Enter a reference or search for words in this translation.");
   hint.Margin = new Thickness(0, 6, 0, 12);
   hint.FontSize = 14;
   help.Children.Add(hint);
   // Only offer a passage that exists in the selected local translation.
   if (source.Verses.FirstOrDefault() is Verse first) {
    var reference = new Hit(first).Reference;
    var open = m.Mini(reference, () => { WriteQuery(reference); Find(); });
    open.HorizontalAlignment = HorizontalAlignment.Left;
    open.ToolTip = T("Find a passage to preview slides.");
    open.MinHeight = 31;
    help.Children.Add(open);
   }
   content.Children.Add(help);
  }

  void SearchError(string message) {
   var warning = Note(message);
   warning.FontSize = 15;
   warning.Foreground = Ui.Bad;
   warning.Margin = new Thickness(0, 18, 12, 10);
   content.Children.Add(warning);
   var retry = m.Mini("Edit search", () => { Query.Focus(); Query.SelectAll(); });
   retry.HorizontalAlignment = HorizontalAlignment.Left;
   content.Children.Add(retry);
  }
 }
}
