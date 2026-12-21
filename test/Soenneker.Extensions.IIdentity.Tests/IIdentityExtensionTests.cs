using System.Linq;
using System.Security.Claims;
using Soenneker.Tests.HostedUnit;
using System.Threading;

namespace Soenneker.Extensions.IIdentity.Tests;

[ClassDataSource<Host>(Shared = SharedType.PerTestSession)]
public class IdentityExtensionTests : HostedUnitTest
{
    public IdentityExtensionTests(Host host) : base(host)
    {
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Role_promotion_is_idempotent(CancellationToken cancellationToken)
    {
        var identity = new ClaimsIdentity([new Claim("jobTitle", "Administrator, Billing")]);

        identity.AddRolesFromJobTitle();
        identity.AddRolesFromJobTitle();

        await Assert.That(identity.FindAll(ClaimTypes.Role).Count()).IsEqualTo(2);
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Malformed_roles_json_is_ignored(CancellationToken cancellationToken)
    {
        var identity = new ClaimsIdentity([new Claim("roles", "not-json")]);

        identity.AddRolesFromRoles();

        await Assert.That(identity.FindAll(ClaimTypes.Role).Any()).IsFalse();
    }

    [Test]
    public async System.Threading.Tasks.Task Role_index_preserves_order_case_and_ownership_across_growth()
    {
        var identity = new ClaimsIdentity([
            new Claim("jobTitle", "A, B, B, a, C, D, E, F, G, H, I, J, K, I"),
            new Claim("roles", "[\"B\", \" L \", \"M\", \"a\", \"L\"]"),
            new Claim(ClaimTypes.Role, "A")
        ]);
        identity.AddRolesFromJobTitle();
        identity.AddRolesFromRoles();
        identity.AddRolesFromJobTitle();
        identity.AddRolesFromRoles();
        var roles = identity.FindAll(ClaimTypes.Role).ToArray();
        await Assert.That(string.Join(",", roles.Select(r => r.Value))).IsEqualTo("A,B,a,C,D,E,F,G,H,I,J,K,L,M");
        await Assert.That(roles.All(r => r.Subject == identity && r.Issuer == ClaimsIdentity.DefaultIssuer)).IsTrue();
    }

    [Test]
    public void Role_index_is_cleared_between_identities()
    {
        const string titles = "one,two,three,four,five,six,seven,eight,nine,ten,11,12,13,14,15,16,17,18,19,20";
        for (int i = 0; i < 3; i++)
        {
            var identity = new ClaimsIdentity([new Claim("jobTitle", titles)]);
            identity.AddRolesFromJobTitle();
            if (string.Join(",", identity.FindAll(ClaimTypes.Role).Select(r => r.Value)) != titles)
                throw new System.InvalidOperationException("Missing roles on a fresh identity.");
        }
    }
}
