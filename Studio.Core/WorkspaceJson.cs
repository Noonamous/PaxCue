using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
namespace Studio.Core;
/// <summary>
/// Compact writing for workspaces. A text box carries about thirty settings and most
/// of them stay at the value its constructor supplies. Those are left out, because the
/// reader fills a missing constructor value with that same default. The same plain
/// reader, including the one in PaxCue 0.2.2, opens the result.
/// Changing a constructor default in the model therefore changes what saved shows
/// mean, exactly as it already does for shows written before a setting existed.
/// </summary>
static class WorkspaceJson{
 internal static readonly JsonSerializerOptions Compact=Make();
 static JsonSerializerOptions Make(){
  var resolver=new DefaultJsonTypeInfoResolver();resolver.Modifiers.Add(OmitDefaults);
  return new(){TypeInfoResolver=resolver};
 }
 static void OmitDefaults(JsonTypeInfo info){
  if(info.Kind!=JsonTypeInfoKind.Object||info.Type.Assembly!=typeof(WorkspaceJson).Assembly)return;
  foreach(var property in info.Properties){
   if(property.AssociatedParameter is not {HasDefaultValue:true} parameter||property.Get==null)continue;
   // A default of a value type (for example "default" for a Guid) is reported as null.
   var usual=parameter.DefaultValue??(property.PropertyType.IsValueType&&Nullable.GetUnderlyingType(property.PropertyType)==null?Activator.CreateInstance(property.PropertyType):null);
   var before=property.ShouldSerialize;
   property.ShouldSerialize=(owner,value)=>!Equals(value,usual)&&(before==null||before(owner,value));
  }
 }
}
