using NullWave.Plugins.Shared;

namespace NullWave.Plugins.KoboldCpp;

/// <summary>KoboldCpp as the local AI backend, through its OpenAI-compatible server.</summary>
public sealed class KoboldCppPlugin : OpenAICompatPlugin
{
    public override string Id => "koboldcpp";
    public override string Name => "KoboldCpp";
    public override string Description => "AI mood playlists and smart shuffle with a model running in KoboldCpp";
    protected override int DefaultPort => 5001;
    protected override JsonMode Json => JsonMode.None;
}
