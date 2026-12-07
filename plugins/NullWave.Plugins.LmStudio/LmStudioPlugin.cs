using NullWave.Plugins.Shared;

namespace NullWave.Plugins.LmStudio;

/// <summary>LM Studio as the local AI backend, through its OpenAI-compatible server.</summary>
public sealed class LmStudioPlugin : OpenAICompatPlugin
{
    public override string Id => "lmstudio";
    public override string Name => "LM Studio";
    public override string Description => "AI mood playlists and smart shuffle with a model loaded in LM Studio";
    protected override int DefaultPort => 1234;
    protected override JsonMode Json => JsonMode.JsonSchema;
}
