using Dordam.Application.Common.Interfaces.Meta;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Configuration;

/// <summary>
/// Exposes the two connect-flow lifetimes to the Application layer without dragging
/// <see cref="MetaOptions"/> across the layer boundary.
/// </summary>
public class FacebookConnectSettings(IOptions<MetaOptions> options) : IFacebookConnectSettings
{
    private readonly MetaOptions _options = options.Value;

    public int StateLifetimeMinutes => _options.StateLifetimeMinutes;

    public int PendingUserTokenLifetimeMinutes => _options.PendingUserTokenLifetimeMinutes;
}
