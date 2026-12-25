using System;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
namespace CuteDefense.LegacyRebuild
{
    public static class LegacyJson
    {
        sealed class Fields : DefaultContractResolver
        {
            protected override JsonProperty CreateProperty(MemberInfo member,MemberSerialization mode)
            {var p=base.CreateProperty(member,mode);if(member.DeclaringType.Namespace=="UnityEngine"&&!(member is FieldInfo))p.Ignored=true;return p;}
        }
        public static string Write(object value)=>JsonConvert.SerializeObject(value,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new Fields(),ReferenceLoopHandling=ReferenceLoopHandling.Ignore});
    }
}
