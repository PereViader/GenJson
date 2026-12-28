using System;
using System.Collections.Generic;

namespace GenJson.Generator;

public record struct ConverterMapping(string TargetTypeName, string ConverterTypeName);

public class ConverterRegistry : IEquatable<ConverterRegistry>
{
    private readonly Dictionary<string, string> _map;
    public readonly EquatableList<ConverterMapping> Mappings;

    public ConverterRegistry(EquatableList<ConverterMapping> mappings)
    {
        Mappings = mappings;
        _map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var mapping in mappings.Value)
        {
            _map[mapping.TargetTypeName] = mapping.ConverterTypeName;
        }
    }

    public string? GetConverterForType(string targetTypeName)
    {
        return _map.TryGetValue(targetTypeName, out var converterTypeName) ? converterTypeName : null;
    }

    public bool Equals(ConverterRegistry? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return Mappings.Equals(other.Mappings);
    }

    public override bool Equals(object? obj) => Equals(obj as ConverterRegistry);
    public override int GetHashCode() => Mappings.GetHashCode();
}
