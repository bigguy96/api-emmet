using System.Text.RegularExpressions;

namespace ApiEmmet.Core.Generation;

internal static class LegacyProjection
{
    // Only projected type names pass through here, never source literals or user templates.
    public static string Type(string declaration, CSharpTypeMapper? mapper)
    {
        var name = declaration.Replace("global::System.DateOnly", "string").Replace("global::System.TimeOnly", "string")
            .Replace("global::System.Text.Json.JsonElement", "global::Newtonsoft.Json.Linq.JToken")
            .Replace("global::System.Threading.Tasks.ValueTask", "global::System.Threading.Tasks.Task");
        return Regex.Replace(name, @"([\w:.]+|>|\])\?", m =>
        {
            var token = m.Groups[1].Value;
            return token is "int" or "long" or "bool" or "float" or "double" or "decimal" or
                "global::System.Guid" or "global::System.TimeSpan" or "global::System.DateTimeOffset" ||
                mapper?.EnumNames.Contains(token) == true ? m.Value : token;
        });
    }

    public static CSharpTemplateContext Map(CSharpTemplateContext model, CSharpTypeMapper? mapper)
    {
        var response = model.Response;
        var condition = response.ConditionForEmptyResponse;
        if (condition != null)
        {
            var negative = condition.Contains("is not");
            var statuses = Regex.Matches(condition, @"\d+").Select(m => "(int)response.StatusCode == " + m.Value);
            condition = (negative ? "!" : "") + "(" + string.Join(" || ", statuses) + ")";
        }
        return model with
        {
            MethodArguments = model.MethodArguments.Select(a => a with { Type = Type(a.Type, mapper) }).ToArray(),
            HeaderParameters = model.HeaderParameters.Select(h => h with
            {
                Type = Type(h.Type, mapper), Serialization = h.Serialization.Replace("!,", ",")
            }).ToArray(),
            Response = response with
            {
                Type = response.Type == null ? null : Type(response.Type, mapper),
                JsonType = response.JsonType == null ? null : Type(response.JsonType, mapper),
                ConditionForEmptyResponse = condition
            },
            Authentication = model.Authentication with
            {
                Credentials = model.Authentication.Credentials.Select(c => c with
                {
                    ScopeExpression = "new string[] { " + c.ScopeExpression[1..^1] + " }"
                }).ToArray()
            }
        };
    }
}
