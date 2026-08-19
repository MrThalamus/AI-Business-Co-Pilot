using Dordam.Api.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Dordam.IntegrationTests.Deployment;

/// <summary>
/// The container-vs-laptop settings. These are the only pieces of behaviour that differ between a
/// local run and Railway, so they are the pieces most likely to be wrong in exactly the place
/// nobody can attach a debugger.
/// </summary>
public class DeploymentConfigurationTests
{
    private static IConfiguration Build(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();

    private sealed class Environment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Dordam.Api";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    // ---- PORT binding ----

    [Fact]
    public void ResolveBindingUrl_BindsAllInterfaces_WhenPortIsSet()
    {
        var url = DeploymentConfiguration.ResolveBindingUrl(Build(("PORT", "8080")));

        // 0.0.0.0, not localhost: a container that binds only the loopback interface is
        // unreachable from the platform's proxy and looks like a crash-free outage.
        Assert.Equal("http://0.0.0.0:8080", url);
    }

    [Fact]
    public void ResolveBindingUrl_HonoursWhateverPortTheHostPicks()
    {
        Assert.Equal("http://0.0.0.0:3571", DeploymentConfiguration.ResolveBindingUrl(Build(("PORT", "3571"))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolveBindingUrl_LeavesKestrelAlone_WhenPortIsAbsent(string? port)
    {
        // Null means "do not call UseUrls", which is what keeps `dotnet run` on the
        // launchSettings port 5112 — the host baked into the Meta app's OAuth redirect URI.
        Assert.Null(DeploymentConfiguration.ResolveBindingUrl(Build(("PORT", port))));
    }

    [Theory]
    [InlineData("http://0.0.0.0:8080")]
    [InlineData("not-a-port")]
    [InlineData("0")]
    [InlineData("70000")]
    public void ResolveBindingUrl_Throws_WhenPortIsSetButUnusable(string port)
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => DeploymentConfiguration.ResolveBindingUrl(Build(("PORT", port))));

        Assert.Contains("PORT", ex.Message, StringComparison.Ordinal);
    }

    // ---- CORS origins ----

    [Fact]
    public void ResolveAllowedOrigins_AllowsTheFrontendUrlVariable()
    {
        var origins = DeploymentConfiguration.ResolveAllowedOrigins(
            Build(("FRONTEND_URL", "https://dordam.vercel.app")));

        Assert.Equal(["https://dordam.vercel.app"], origins);
    }

    [Fact]
    public void ResolveAllowedOrigins_RejectsAnyOtherOrigin()
    {
        var origins = DeploymentConfiguration.ResolveAllowedOrigins(
            Build(("FRONTEND_URL", "https://dordam.vercel.app")));

        Assert.DoesNotContain("https://not-dordam.example", origins);
        Assert.DoesNotContain("http://localhost:3000", origins);
    }

    [Fact]
    public void ResolveAllowedOrigins_TrimsTrailingSlash()
    {
        // A browser sends the origin with no trailing slash, and CORS matching is exact — pasting
        // the URL straight out of the Vercel dashboard would otherwise block every call.
        var origins = DeploymentConfiguration.ResolveAllowedOrigins(
            Build(("FRONTEND_URL", "https://dordam.vercel.app/")));

        Assert.Equal(["https://dordam.vercel.app"], origins);
    }

    [Fact]
    public void ResolveAllowedOrigins_KeepsTheConfiguredArrayAlongsideTheVariable()
    {
        var origins = DeploymentConfiguration.ResolveAllowedOrigins(Build(
            ("Cors:AllowedOrigins:0", "http://localhost:3000"),
            ("FRONTEND_URL", "https://dordam.vercel.app")));

        Assert.Equal(["http://localhost:3000", "https://dordam.vercel.app"], origins);
    }

    [Fact]
    public void ResolveAllowedOrigins_DoesNotRepeatAnOriginGivenTwice()
    {
        var origins = DeploymentConfiguration.ResolveAllowedOrigins(Build(
            ("Cors:AllowedOrigins:0", "https://dordam.vercel.app"),
            ("FRONTEND_URL", "https://dordam.vercel.app/")));

        Assert.Equal(["https://dordam.vercel.app"], origins);
    }

    [Fact]
    public void ResolveAllowedOrigins_IsEmpty_WhenNothingIsConfigured()
    {
        Assert.Empty(DeploymentConfiguration.ResolveAllowedOrigins(Build()));
    }

    // ---- Swagger exposure ----

    [Fact]
    public void IsSwaggerEnabled_InDevelopment_WithoutAnyFlag()
    {
        Assert.True(DeploymentConfiguration.IsSwaggerEnabled(Build(), new Environment(Environments.Development)));
    }

    [Fact]
    public void IsSwaggerEnabled_IsOffInProduction_ByDefault()
    {
        Assert.False(DeploymentConfiguration.IsSwaggerEnabled(Build(), new Environment(Environments.Production)));
    }

    [Fact]
    public void IsSwaggerEnabled_InProduction_OnlyWhenExplicitlyTurnedOn()
    {
        Assert.True(DeploymentConfiguration.IsSwaggerEnabled(
            Build(("Swagger:Enabled", "true")), new Environment(Environments.Production)));
    }
}
