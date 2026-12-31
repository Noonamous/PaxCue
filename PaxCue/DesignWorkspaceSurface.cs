using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PresenterStudio;

/// <summary>Reserve a 16:9 slot, then let Surface draw directly into those pixels.
/// Keeping text in vector form avoids a second image scaling pass at fractional DPI.</summary>
sealed class DesignPreview : Decorator {
 internal DesignPreview(Surface face) {
  Child = face;
  Quality(face);
  VerticalAlignment = VerticalAlignment.Top;
 }
 internal static void Quality(Surface face) {
  face.SnapsToDevicePixels = true;
  RenderOptions.SetBitmapScalingMode(face, BitmapScalingMode.HighQuality);
  TextOptions.SetTextFormattingMode(face, TextFormattingMode.Ideal);
  TextOptions.SetTextRenderingMode(face, TextRenderingMode.Grayscale);
 }
 protected override Size MeasureOverride(Size constraint) {
  var width = Math.Min(constraint.Width, constraint.Height * 16 / 9);
  if (!double.IsFinite(width)) width = 320;
  var size = new Size(width, width * 9 / 16);
  Child?.Measure(size);
  return size;
 }
}
