using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NullWave.Helpers;

/// <summary>Hidden = unlocked by an Easter egg: local only, unsigned, never listed before it is unlocked.</summary>
public enum BadgeKind { Granted, Computed, Hidden }
public enum BadgeCategory { Milestone, Community, Special }

public record BadgeRule
{
    [JsonPropertyName("metric")]
    public string Metric { get; init; } = "";
    
    [JsonPropertyName("op")]
    public string Op { get; init; } = "";
    
    [JsonPropertyName("value")]
    public JsonElement Value { get; init; }
    
    /// <summary>The rule value as a number, or 0 if it isn't one.</summary>
    public double GetDoubleValue() => Value.ValueKind == JsonValueKind.Number ? Value.GetDouble() : 0;
    /// <summary>The rule value as a whole number, or 0 if it isn't a number.</summary>
    public int GetIntValue() => Value.ValueKind == JsonValueKind.Number ? Value.GetInt32() : 0;
    /// <summary>The rule value as true/false.</summary>
    public bool GetBoolValue() => Value.ValueKind is JsonValueKind.True or JsonValueKind.False && Value.GetBoolean();
    /// <summary>The rule value as text, or empty.</summary>
    public string GetStringValue() => Value.ValueKind == JsonValueKind.String ? Value.GetString() ?? "" : "";
}

public record BadgeDefinition
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";
    
    [JsonPropertyName("kind")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public BadgeKind Kind { get; init; }
    
    [JsonPropertyName("category")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public BadgeCategory Category { get; init; }
    
    [JsonPropertyName("icon")]
    public string Icon { get; init; } = "";
    
    [JsonPropertyName("color")]
    public string Color { get; init; } = "";
    
    [JsonPropertyName("nameKey")]
    public string NameKey { get; init; } = "";
    
    [JsonPropertyName("descKey")]
    public string DescKey { get; init; } = "";
    
    [JsonPropertyName("rule")]
    public BadgeRule? Rule { get; init; }
}
