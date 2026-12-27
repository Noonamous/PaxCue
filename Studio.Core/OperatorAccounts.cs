using System.Security.Cryptography;
using System.Text;
namespace Studio.Core;
public enum OperatorRole{Everything,RunService}
/// <summary>A person who uses this computer. Only a salted hash of the PIN is kept.</summary>
public sealed record OperatorAccount(string Name,OperatorRole Role,string Salt,string Hash){
 static string Digest(string pin,string salt)=>Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pin),Convert.FromHexString(salt),200_000,HashAlgorithmName.SHA256,32));
 public static OperatorAccount Create(string name,OperatorRole role,string pin){if(string.IsNullOrWhiteSpace(name)||name.Length>60)throw new InvalidDataException("Enter a name.");if(pin.Length is <4 or >60)throw new InvalidDataException("Use a PIN of at least 4 characters.");var salt=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));return new(name.Trim(),role,salt,Digest(pin,salt));}
 public bool Opens(string pin)=>CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Digest(pin,Salt)),Encoding.ASCII.GetBytes(Hash));
 /// <summary>Someone must always be able to change everything, or the list could lock the owner out.</summary>
 public static OperatorAccount[] Check(OperatorAccount[] list){if(list.Length>0&&!list.Any(a=>a.Role==OperatorRole.Everything))throw new InvalidDataException("Keep at least one person who can change everything.");if(list.GroupBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new InvalidDataException("Two people have the same name.");return list;}
}
