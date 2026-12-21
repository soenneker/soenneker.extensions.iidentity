using System;
using System.Collections.Generic;
using System.Security.Claims;

namespace Soenneker.Extensions.IIdentity;

internal ref struct RoleIndex
{
    private readonly ClaimsIdentity _identity;
    private readonly Span<string?> _buffer;
    [ThreadStatic]
    private static HashSet<string>? _cached;
    private int _count;
    private HashSet<string>? _set;

    public RoleIndex(ClaimsIdentity identity, Span<string?> buffer)
    {
        _identity = identity;
        if (identity.GetType() != typeof(ClaimsIdentity))
            return;

        _buffer = buffer;
        foreach (Claim claim in identity.Claims)
        {
            if (string.Equals(claim.Type, ClaimTypes.Role, StringComparison.OrdinalIgnoreCase))
                Remember(claim.Value);
        }
    }

    public void Add(ReadOnlySpan<char> role, string? original = null)
    {
        if (_buffer.IsEmpty)
        {
            // Preserve virtual claim lookup and insertion for custom identities.
            string value = original ?? role.ToString();
            if (!_identity.HasClaim(ClaimTypes.Role, value))
                _identity.AddClaim(new Claim(ClaimTypes.Role, value));
            return;
        }

        if (_set is not null)
        {
            if (_set.GetAlternateLookup<ReadOnlySpan<char>>().Contains(role))
                return;
        }
        else
        {
            for (int i = 0; i < _count; i++)
            {
                if (role.SequenceEqual(_buffer[i]))
                    return;
            }
        }

        string text = original ?? role.ToString();
        Remember(text);
        AddClaim(_identity, text);
    }

    private void Remember(string role)
    {
        if (_count < _buffer.Length)
        {
            _buffer[_count++] = role;
            return;
        }

        if (_set is null)
        {
            _set = _cached ?? new HashSet<string>(16, StringComparer.Ordinal);
            _cached = null;
            foreach (string? item in _buffer)
                _set.Add(item!);
        }

        _set.Add(role);
    }

    public void Dispose()
    {
        if (_set is null || _set.Capacity > 512)
            return;

        // Reuse only the bounded backing storage. Never retain claims across calls.
        _set.Clear();
        _cached = _set;
    }

    internal static void AddClaim(ClaimsIdentity identity, string role)
    {
        Claim claim = identity.GetType() == typeof(ClaimsIdentity)
            ? new Claim(ClaimTypes.Role, role, ClaimValueTypes.String, ClaimsIdentity.DefaultIssuer, ClaimsIdentity.DefaultIssuer, identity)
            : new Claim(ClaimTypes.Role, role);
        identity.AddClaim(claim);
    }
}
