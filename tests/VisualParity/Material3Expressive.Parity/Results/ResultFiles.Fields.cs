using System.Text.Json.Nodes;

namespace Material3Expressive.Parity;

public static partial class ResultFiles
{
    // Only paired results can have a category conflict. A captured measurement cannot be mixed.
    private const string Mixed = "mixed";
    private static readonly string[] Categories = [.. Measurement.Categories, Mixed];

    static string Category(FieldDifference f) => f.Expected is { } e && f.Actual is { } a && e.Category != a.Category
        ? Mixed : (f.Expected ?? f.Actual)!.Category;

    static JsonObject WriteField(FieldDifference f, string category)
    {
        var result = new JsonObject { ["status"] = f.Status };
        var e = f.Expected;
        var a = f.Actual;
        if (category == Mixed) result["category"] = Pair(N(e?.Category), N(a?.Category));
        result["kind"] = Pair(N(e?.Kind), N(a?.Kind));
        result["unit"] = Pair(N(e?.Unit), N(a?.Unit));
        result["space"] = Pair(N(e?.Space), N(a?.Space));
        result["definition"] = Pair(N(e?.Definition), N(a?.Definition));
        var expectedComponents = e?.ComponentNames();
        var actualComponents = a?.ComponentNames();
        if (expectedComponents is { Length: > 0 } || actualComponents is { Length: > 0 })
            result["components"] = Pair(N(expectedComponents), N(actualComponents));
        result["source"] = Pair(N(e?.Source), N(a?.Source));
        if (e is { Status: "measured", Reason: not null } || a is { Status: "measured", Reason: not null })
            result["measurementReason"] = Pair(N(e?.Reason), N(a?.Reason));

        JsonNode? Value(Measurement? m) => m is null ? new JsonObject { ["status"] = "absent" }
            : m.Status != "measured" ? new JsonObject { ["status"] = m.Status, ["reason"] = m.Reason }
            : m.Kind switch
            {
                "number" => N(m.Numbers![0]), "string" => N(m.Strings![0]), "strings" => N(m.Strings),
                "boolean" => N(m.Boolean), _ => N(m.Numbers)
            };
        var ev = Value(e);
        var av = Value(a);
        if (JsonNode.DeepEquals(ev, av)) result["value"] = ev;
        else { result["compose"] = ev; result["avalonia"] = av; }
        if (f.Delta is not null && f.Status != "equal") result["delta"] = f.Delta.Length == 1 ? N(f.Delta[0]) : N(f.Delta);
        if (f.Issue is not null) result["issue"] = N(f.Issue);
        if (f.Reason is not null) result["reason"] = f.Reason;
        return result;
    }

    static FieldDifference ReadField(string name, string category, JsonObject field)
    {
        Measurement? ReadMeasurement(string side)
        {
            var value = field.ContainsKey("value") ? field["value"] : field[side];
            var status = value is JsonObject unavailable ? Text(unavailable["status"]) : "measured";
            if (status == "absent") return null;
            string Property(string key) => Text(Side(field[key], side));
            var kind = Property("kind");
            var numbers = status != "measured" || kind is "string" or "strings" or "boolean" ? null
                : kind == "number" ? new[] { Get<double>(value) } : Get<double[]>(value);
            return new(name, category == Mixed ? Property("category") : category, kind,
                Property("unit"), Property("space"), Property("definition"), Property("source"), status,
                Numbers: numbers, Strings: status != "measured" ? null : kind == "string" ? [Text(value)]
                    : kind == "strings" ? Get<string[]>(value) : null,
                Reason: status == "measured" ? Side(field["measurementReason"], side)?.GetValue<string>() : Text(value!["reason"]),
                Boolean: status == "measured" && kind == "boolean" ? Get<bool>(value) : null,
                Components: Side(field["components"], side) is { } components ? Get<string[]>(components) : null);
        }
        var e = ReadMeasurement("compose");
        var a = ReadMeasurement("avalonia");
        var status = Text(field["status"]);
        double[]? delta = field["delta"] is { } d ? d is JsonArray ? Get<double[]>(d) : [Get<double>(d)]
            : status == "equal" && e?.Numbers is { } numbers ? new double[numbers.Length] : null;
        return new(name, status, e, a, delta, field["reason"]?.GetValue<string>(),
            Get<ComparisonIssue?>(field["issue"]));
    }
}
