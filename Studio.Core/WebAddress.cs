namespace Studio.Core;
public static class WebAddress{
 public static bool Valid(string? text)=>text is {Length:>0 and <=2000}&&!text.Any(char.IsControl)&&Uri.TryCreate(text,UriKind.Absolute,out var u)&&(u.Scheme is "http" or "https")&&u.Host.Length>0&&u.UserInfo.Length==0;
 public static string Host(string text)=>Uri.TryCreate(text,UriKind.Absolute,out var u)?u.Host:"";
 /// <summary>Adds https when the scheme was left off, as people type addresses.</summary>
 public static string Normalize(string text){text=text.Trim();if(text.Length>0&&!text.Contains("://"))text="https://"+text;if(!Valid(text))throw new InvalidDataException("Enter a web address such as https://example.org.");return new Uri(text).AbsoluteUri;}
}
