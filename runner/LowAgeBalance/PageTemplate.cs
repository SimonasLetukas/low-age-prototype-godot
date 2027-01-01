using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace LowAgeBalance;

/// <summary>A page in one file that works on its own: a template (the html files next to this one) with its data filled in.</summary>
public static class PageTemplate
{
    private const string DataMark = "/*DATA*/null";

    private static readonly JsonSerializerSettings Json = new()
    {
        // Names of things are keys here, too, and stay as they are
        ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false } }
    };

    /// <param name="template">How the page looks and works, with <c>/*DATA*/null</c> where the data goes.</param>
    public static string Fill(string template, object data) => template.Contains(DataMark)
        ? template.Replace(DataMark, JsonConvert.SerializeObject(data, Json).Replace("</", "<\\/"))
        : throw new ArgumentException($"The template has no {DataMark}.");
}
