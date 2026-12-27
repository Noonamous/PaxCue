using System.Net;
namespace Studio.Core;
public static class NetworkVideoEndpoint{
 public static Uri Parse(string text,bool listen){
  if(string.IsNullOrWhiteSpace(text)||text.Length>2048||text.Any(char.IsControl)||!Uri.TryCreate(text,UriKind.Absolute,out var uri)||uri.Scheme is not ("rtmp" or "rtmps" or "rtsp" or "srt" or "http" or "https")||string.IsNullOrWhiteSpace(uri.Host)||!string.IsNullOrEmpty(uri.Fragment)||uri.Scheme!="srt"&&uri.AbsolutePath.Length<2||uri.Scheme is "http" or "https"&&(listen||!uri.AbsolutePath.EndsWith(".m3u8",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Enter an RTMP, RTMPS, RTSP, SRT or HLS (.m3u8) video address.");
  if(uri.Scheme=="srt")return SrtEndpoint.Normalize(uri,listen);
  if(listen){
   if(uri.Scheme!="rtmp"||uri.UserInfo.Length>0||uri.Query.Length>0||!IPAddress.TryParse(uri.Host,out var ip)||!RemoteScope.AllowedBind(ip)||uri.Port<1024||uri.Port>65535)throw new InvalidDataException("Receive mode requires an explicit loopback or private IPv4 RTMP address and port (1024–65535). No wildcard/public listener.");
  }
  return uri;
 }
}
