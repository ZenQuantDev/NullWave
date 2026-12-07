using NullWave.Plugins.Shared;

namespace NullWave.Plugins.Jan;

/// <summary>Jan as the local AI backend, through its OpenAI-compatible server.</summary>
public sealed class JanPlugin : OpenAICompatPlugin
{
    public override string Id => "jan";
    public override string Name => "Jan";
    public override string Description => "AI mood playlists and smart shuffle with a model running in Jan";
    protected override int DefaultPort => 1337;
    protected override JsonMode Json => JsonMode.JsonObject;
    protected override bool RequiresKey => true;
}
