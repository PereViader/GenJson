using System;
using System.Collections.Generic;

namespace GenJson.RoslynShared
{
    internal readonly record struct ConverterMapping(string TargetTypeName, string ConverterTypeName);

    internal sealed class ConverterRegistry : IEquatable<ConverterRegistry>
    {
        private readonly Dictionary<string, string> _map;
        private readonly ConverterMapping[] _mappings;
        private readonly int _hashCodeCache;

        public ConverterRegistry(IReadOnlyList<ConverterMapping> mappings)
        {
            if (mappings == null)
            {
                throw new ArgumentNullException(nameof(mappings));
            }

            int count = mappings.Count;
            _mappings = new ConverterMapping[count];
            _map = new Dictionary<string, string>(count, StringComparer.Ordinal);

            int hash = 17;
            for (int i = 0; i < count; i++)
            {
                var mapping = mappings[i];
                _mappings[i] = mapping;
                _map[mapping.TargetTypeName] = mapping.ConverterTypeName;
                hash = unchecked(hash * 23 + mapping.GetHashCode());
            }

            _hashCodeCache = hash;
        }

        public string? GetConverterForType(string targetTypeName)
        {
            return _map.TryGetValue(targetTypeName, out var converterTypeName) ? converterTypeName : null;
        }

        public bool Equals(ConverterRegistry? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (_hashCodeCache != other._hashCodeCache || _mappings.Length != other._mappings.Length)
            {
                return false;
            }

            for (int i = 0; i < _mappings.Length; i++)
            {
                if (!_mappings[i].Equals(other._mappings[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object? obj) => Equals(obj as ConverterRegistry);
        public override int GetHashCode() => _hashCodeCache;
    }
}
