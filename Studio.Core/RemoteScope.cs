using System.Net;
using System.Net.Sockets;
namespace Studio.Core;
public static class RemoteScope{
 public static bool PrivateV4(IPAddress address){
  if(address.AddressFamily!=AddressFamily.InterNetwork)return false;var b=address.GetAddressBytes();return b[0]==10||b[0]==172&&b[1]>=16&&b[1]<=31||b[0]==192&&b[1]==168;
 }
 public static bool AllowedBind(IPAddress address)=>IPAddress.IsLoopback(address)&&address.AddressFamily==AddressFamily.InterNetwork||PrivateV4(address);
}
