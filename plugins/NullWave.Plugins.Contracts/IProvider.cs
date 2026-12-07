namespace NullWave.Plugins.Contracts;

/// <summary>
/// A plugin that serves one or more provider kinds through the host's provider registry.
/// Implement the kind interfaces (<see cref="IWeatherProvider"/>, <see cref="IMetadataProvider"/>, ...):
/// the registry lists the provider under every kind it implements. <see cref="ProviderDescriptor.Kind"/>
/// is the primary kind, used for display.
/// </summary>
public interface IProvider : IPlugin
{
    ProviderDescriptor Descriptor { get; }
}
