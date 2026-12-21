using System;
using System.Security.Claims;
using System.Text.Json;
using Soenneker.Extensions.String;
using Soenneker.Utils.Json;

namespace Soenneker.Extensions.IIdentity;

// ReSharper disable once InconsistentNaming
/// <summary>
/// Represents the i identity extension.
/// </summary>
public static class IIdentityExtension
{
    private const string _jobTitleClaimType = "jobTitle";
    private const string _rolesClaimType = "roles";

    /// <summary>
    /// Adds role claims by parsing the comma-separated "jobTitle" claim into ClaimTypes.Role claims.
    /// Existing role claims with the same exact value are not duplicated.
    /// </summary>
    public static void AddRolesFromJobTitle(this System.Security.Principal.IIdentity? identity)
    {
        if (identity is not ClaimsIdentity ci)
            return;

        string? value = ci.FindFirst(_jobTitleClaimType)
                          ?.Value;

        if (value.IsNullOrWhiteSpace())
            return;

        ReadOnlySpan<char> span = value.AsSpan();

        int comma = span.IndexOf(',');
        if (comma < 0)
        {
            AddRoleIfMissing(ci, value.Trim());
            return;
        }

        RoleBuffer buffer = default;
        using var existing = new RoleIndex(ci, buffer);
        while (true)
        {
            ReadOnlySpan<char> role = (comma < 0 ? span : span[..comma]).Trim();
            if (!role.IsEmpty)
                existing.Add(role);

            if (comma < 0)
                return;

            span = span[(comma + 1)..];
            comma = span.IndexOf(',');
        }
    }

    /// <summary>
    /// Adds role claims by parsing the JSON array in the "roles" claim into ClaimTypes.Role claims.
    /// Malformed JSON is ignored and existing role claims with the same exact value are not duplicated.
    /// </summary>
    public static void AddRolesFromRoles(this System.Security.Principal.IIdentity? identity)
    {
        if (identity is not ClaimsIdentity ci)
            return;

        string? value = ci.FindFirst(_rolesClaimType)
                          ?.Value;
        if (string.IsNullOrWhiteSpace(value))
            return;

        // Deserialize to array (cheaper than List<T>). Still allocates the strings (unavoidable).
        string[]? roles;

        try
        {
            roles = JsonUtil.Deserialize<string[]>(value, LibraryJsonContext.Get<string[]>());
        }
        catch (JsonException)
        {
            return;
        }

        if (roles is null || roles.Length == 0)
            return;

        if (roles.Length == 1)
        {
            string? role = roles[0]?.Trim();
            if (!string.IsNullOrEmpty(role))
                AddRoleIfMissing(ci, role);
            return;
        }

        RoleBuffer buffer = default;
        using var existing = new RoleIndex(ci, buffer);
        for (var i = 0; i < roles.Length; i++)
        {
            string? roleStr = roles[i];

            if (string.IsNullOrEmpty(roleStr))
                continue;

            ReadOnlySpan<char> roleSpan = roleStr.AsSpan();
            ReadOnlySpan<char> trimmed = roleSpan.Trim();

            if (trimmed.IsEmpty)
                continue;

            existing.Add(trimmed, trimmed.Length == roleSpan.Length ? roleStr : null);
        }
    }

    private static void AddRoleIfMissing(ClaimsIdentity identity, string role)
    {
        if (!identity.HasClaim(ClaimTypes.Role, role))
            RoleIndex.AddClaim(identity, role);
    }
}
