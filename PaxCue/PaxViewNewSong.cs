using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow {
 sealed record SongStep(int Number, string Color, Cue Slide) {
  public override string ToString() => $"{Number}   {Slide.Name}   {Slide.Visual.Elements[0].Value}";
 }

 // Each visit in the order references a source cue. Repeating a chorus previews
 // the same slide again and never copies another slide into the presentation.
 sealed class SongStepLine : DockPanel {
  readonly TextBlock number = Ui.Words("", 12, Ui.Soft);
  readonly TextBlock name = Ui.Words("", 12, Ui.Text, true);
  readonly TextBlock words = Ui.Words("", 13);
  readonly Border label = new() { CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 3, 7, 4) };

  public SongStepLine() {
   number.MinWidth = 23;
   number.Margin = new Thickness(0, 0, 3, 0);
   Children.Add(number);
   name.MaxWidth = 100;
   label.Child = name;
   label.Margin = new Thickness(0, 0, 9, 0);
   label.VerticalAlignment = VerticalAlignment.Center;
   Children.Add(label);
   words.MaxHeight = 38;
   words.TextWrapping = TextWrapping.Wrap;
   Children.Add(words);
   DataContextChanged += (_, e) => {
    if (e.NewValue is not SongStep step) return;
    var color = Tone(step.Color);
    label.Background = color;
    name.Foreground = CueInk(color);
    name.Text = step.Slide.Name;
    number.Text = step.Number.ToString();
    words.Text = step.Slide.Visual.Elements[0].Value;
    ToolTip = step.ToString();
    AutomationProperties.SetName(this, step.ToString());
   };
  }
 }

 static SongStep[] SongSteps(Presentation draft) {
  var groups = draft.Groups.ToDictionary(g => g.Id);
  var cues = draft.Cues.ToDictionary(c => c.Id);
  var order = draft.Arrangements.FirstOrDefault()?.GroupIds ?? draft.Groups.Select(g => g.Id).ToArray();
  var steps = new List<SongStep>();
  foreach (var id in order) {
   var section = groups[id];
   foreach (var cue in section.CueIds) steps.Add(new SongStep(steps.Count + 1, section.Color, cues[cue]));
  }
  return steps.ToArray();
 }

 void NewPresentation() {
  var dock = new DockPanel { Margin = new Thickness(20, 12, 20, 16) };
  var w = new Window {
   Title = T("New song or presentation"), Owner = this, Width = Math.Min(1016, SystemParameters.WorkArea.Width),
   Height = Math.Min(700, SystemParameters.WorkArea.Height), MinWidth = 700, MinHeight = 460,
   WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.Ground, Foreground = Ui.Text,
   FontFamily = Ui.Face, FontSize = 13, ShowInTaskbar = false, Resources = Resources, Content = dock
  };
  WindowFrame.Dress(w);
  newSongWindow = w;
  w.Closed += (_, _) => newSongWindow = null;

  var bottom = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
  DockPanel.SetDock(bottom, Dock.Bottom);
  dock.Children.Add(bottom);
  var actions = new StackPanel { Orientation = Orientation.Horizontal };
  DockPanel.SetDock(actions, Dock.Right);
  bottom.Children.Add(actions);
  var status = new TextBlock {
   Foreground = Ui.Soft, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0),
   TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 48
  };
  LiveRegions.Region(status);
  bottom.Children.Add(status);

  var right = new Grid();
  var sheet = new Border {
   Background = Ui.Panel, CornerRadius = new CornerRadius(15),
   Child = right, Width = 390, Padding = new Thickness(15), Margin = new Thickness(18, 0, 0, 0)
  };
  DockPanel.SetDock(sheet, Dock.Right);
  dock.Children.Add(sheet);
  dock.SizeChanged += (_, e) => {
   if (e.WidthChanged) sheet.Width = Math.Clamp(Math.Round(e.NewSize.Width * .4), 278, 490);
  };
  var left = new DockPanel();
  dock.Children.Add(left);
  var top = new StackPanel();
  DockPanel.SetDock(top, Dock.Top);
  left.Children.Add(top);
  TextBox field(Panel parent, string label, int column = 0) {
   var pair = new StackPanel { Margin = new Thickness(column > 0 ? 10 : 0, 0, 0, 10) };
   var tag = Ui.Words(label, 12, Ui.Soft);
   tag.Margin = new Thickness(0, 0, 0, 4);
   pair.Children.Add(tag);
   var input = new TextBox { MinHeight = 34, Margin = new Thickness(0), FontSize = 14, Padding = new Thickness(11, 5, 11, 5) };
   AutomationProperties.SetName(input, label);
   AutomationProperties.SetLabeledBy(input, tag);
   pair.Children.Add(input);
   Grid.SetColumn(pair, column);
   parent.Children.Add(pair);
   return input;
  }
  var title = field(top, "Title");
  title.MinHeight = 39;
  title.FontSize = 17;
  title.FontWeight = FontWeights.SemiBold;
  var meta = new Grid();
  meta.ColumnDefinitions.Add(new ColumnDefinition());
  meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(148) });
  meta.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(73) });
  top.Children.Add(meta);
  var author = field(meta, "Author");
  var ccli = field(meta, "CCLI song number", 1);
  var key = field(meta, "Key", 2);

  var format = new DockPanel { Margin = new Thickness(0, 3, 0, 8) };
  top.Children.Add(format);
  var lines = Segments("Lines on each slide", ["1", "2", "3", "4"], 1, _ => {});
  lines.Background = Ui.Panel;
  DockPanel.SetDock(lines, Dock.Right);
  format.Children.Add(lines);
  var amount = Ui.Words("Lines on each slide", 12, Ui.Soft);
  amount.Margin = new Thickness(8, 0, 8, 0);
  DockPanel.SetDock(amount, Dock.Right);
  format.Children.Add(amount);
  var lyricLabel = Ui.Words("Lyrics", 17, Ui.Text, true);
  format.Children.Add(lyricLabel);
  var help = Note("Start a part with Verse 1, Chorus or Bridge on its own line. Repeat a heading to repeat that part. Chords go in brackets, such as [G].");
  help.Margin = new Thickness(0, 8, 0, 0);
  help.LineHeight = 18;
  DockPanel.SetDock(help, Dock.Bottom);
  left.Children.Add(help);
  var edit = new Grid();
  left.Children.Add(edit);
  var lyrics = new TextBox {
   AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
   VerticalContentAlignment = VerticalAlignment.Top, FontSize = 16, MaxLength = 200000,
   Margin = new Thickness(0), Padding = new Thickness(14, 11, 12, 12)
  };
  AutomationProperties.SetName(lyrics, "Lyrics");
  AutomationProperties.SetLabeledBy(lyrics, lyricLabel);
  AutomationProperties.SetHelpText(lyrics, help.Text);
  edit.Children.Add(lyrics);
  var hint = Note("Paste lyrics here or leave this blank to start a presentation.");
  hint.FontSize = 15;
  hint.Margin = new Thickness(15, 12, 17, 8);
  hint.IsHitTestVisible = false;
  edit.Children.Add(hint);

  // The selected preview is a vector Surface. There is deliberately no take
  // action in this dialog. Only the two explicit Add actions change the draft.
  right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
  var pictureRow = new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MaxHeight = 204 };
  right.RowDefinitions.Add(pictureRow);
  right.SizeChanged += (_, e) => {
   if (e.WidthChanged && e.NewSize.Width > 0) pictureRow.MaxHeight = Math.Ceiling(e.NewSize.Width * 9 / 16);
  };
  right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
  right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 92 });
  var previewTitle = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
  right.Children.Add(previewTitle);
  var position = Ui.Words("", 13, Ui.Soft);
  DockPanel.SetDock(position, Dock.Right);
  previewTitle.Children.Add(position);
  previewTitle.Children.Add(Ui.Words("Audience preview", 16, Ui.Text, true));
  var face = new Surface();
  var sample = new DesignPreview(face) { HorizontalAlignment = HorizontalAlignment.Center };
  Grid.SetRow(sample, 1);
  right.Children.Add(sample);
  var header = Ui.Words("Song order", 15, Ui.Text, true);
  header.Margin = new Thickness(0, 12, 0, 7);
  Grid.SetRow(header, 2);
  right.Children.Add(header);
  var order = new ListBox {
   Background = Ui.Clear, BorderThickness = new Thickness(0),
   ItemTemplate = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(SongStepLine)) }
  };
  Grid.SetRow(order, 3);
  AutomationProperties.SetName(order, T("Song order"));
  AutomationProperties.SetLabeledBy(order, header);
  ScrollViewer.SetHorizontalScrollBarVisibility(order, ScrollBarVisibility.Disabled);
  ScrollViewer.SetVerticalScrollBarVisibility(order, ScrollBarVisibility.Auto);
  ScrollViewer.SetCanContentScroll(order, true);
  VirtualizingPanel.SetIsVirtualizing(order, true);
  VirtualizingPanel.SetVirtualizationMode(order, VirtualizationMode.Recycling);
  right.Children.Add(order);
  order.SizeChanged += (_, e) => {
   if (e.HeightChanged && e.NewSize.Height > 0 && order.SelectedItem is SongStep current)
    order.ScrollIntoView(current);
  };
  order.SelectionChanged += (_, _) => {
   if (order.SelectedItem is not SongStep step) return;
   position.Text = $"{step.Number} / {order.Items.Count}";
   face.Preview(step.Slide);
   AutomationProperties.SetName(face, T("Audience preview") + ", " + step);
  };
  void notice(string text, bool warning = false) {
   status.Text = text;
   status.ToolTip = text;
   status.Foreground = warning ? Ui.Bad : Ui.Soft;
  }
  int per = 2;
  void draw() {
   hint.Visibility = lyrics.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
   try {
    var draft = SongText.Build(string.IsNullOrWhiteSpace(title.Text) ? "Untitled" : title.Text, lyrics.Text, per);
    var selected = order.SelectedIndex;
    var steps = SongSteps(draft);
    order.ItemsSource = steps;
    order.SelectedIndex = Math.Clamp(selected, 0, steps.Length - 1);
    order.ScrollIntoView(order.SelectedItem);
    sample.Visibility = Visibility.Visible;
    var same = doc.Library.FirstOrDefault(x => title.Text.Trim() != "" &&
     LibraryMaintenance.TitleKey(x.Title) == LibraryMaintenance.TitleKey(title.Text));
    if (same != null) notice(string.Format(T("The library already has {0} ({1})."), same.Title, LibrarySearch.Identity(same)), true);
    else notice(draft.Cues.Length + " " + T(draft.Cues.Length == 1 ? "slide" : "slides") +
     (steps.Length == draft.Cues.Length ? "" : "     " + string.Format(T("{0} in order"), steps.Length)));
   } catch (InvalidDataException e) {
    order.ItemsSource = null;
    sample.Visibility = Visibility.Hidden;
    position.Text = "";
    notice(T(e.Message), true);
   }
  }
  void add(bool toService) {
   Presentation p;
   try {
    p = SongText.Build(title.Text, lyrics.Text, per,
     new SongMetadata(Author: author.Text.Trim(), Ccli: ccli.Text.Trim(), Key: key.Text.Trim()));
   } catch (InvalidDataException e) {
    notice(T(e.Message), true);
    if (string.IsNullOrWhiteSpace(title.Text)) title.Focus();
    return;
   }
   KeepNewPresentation(p, toService, w);
  }
  foreach (var b in new[] { Mini("Cancel", w.Close), Mini("Add to library", () => add(false)),
   Primary(Mini("Add to service", () => add(true))) }) {
   b.Margin = new Thickness(7, 0, 0, 0);
   b.Padding = new Thickness(14, 6, 14, 7);
   b.MinHeight = 35;
   actions.Children.Add(b);
  }
  lines.SelectionChanged += (_, _) => { if (lines.SelectedIndex >= 0) { per = lines.SelectedIndex + 1; draw(); } };
  title.TextChanged += (_, _) => draw();
  lyrics.TextChanged += (_, _) => draw();
  draw();
  w.Loaded += (_, _) => title.Focus();
  if (verify) { w.Opacity = 0; w.ShowActivated = false; w.Show(); } else w.ShowDialog();
 }
}
