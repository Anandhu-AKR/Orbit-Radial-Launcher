using Orbit.Infrastructure.Security;
using Orbit.Infrastructure.Serialization;
using Xunit;

namespace Orbit.Infrastructure.Tests;

public class InfrastructureTests
{
    [Fact]
    public void ProtectionService_Roundtrip_ProtectsAndUnprotects()
    {
        var service = new ProtectionService();
        var plain = "Secret snippet content 123!";

        var encrypted = service.Protect(plain);
        Assert.NotEqual(plain, encrypted);

        var decrypted = service.Unprotect(encrypted);
        Assert.Equal(plain, decrypted);
    }

    [Fact]
    public void TemplateEngine_ResolvesDateVariable()
    {
        var engine = new TemplateEngine();
        var template = "Today is {{date}}";

        var resolved = engine.Resolve(template, "yyyy-MM-dd");
        Assert.Equal($"Today is {DateTime.Now:yyyy-MM-dd}", resolved);
    }

    [Fact]
    public void TemplateEngine_GetUnresolvedVariables_FindsUnknowns()
    {
        var engine = new TemplateEngine();
        var template = "Hello {{date}}, user {{username}}!";

        var unresolved = engine.GetUnresolvedVariables(template);
        Assert.Contains("username", unresolved);
        Assert.DoesNotContain("date", unresolved);
    }
}
