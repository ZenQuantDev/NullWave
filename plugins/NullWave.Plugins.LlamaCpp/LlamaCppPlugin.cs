using NullWave.Plugins.Shared;

namespace NullWave.Plugins.LlamaCpp;

/// <summary>llama.cpp as the local AI backend, through its OpenAI-compatible server.</summary>
public sealed class LlamaCppPlugin : OpenAICompatPlugin
{
    public override string Id => "llamacpp";
    public override string Name => "llama.cpp";
    public override string Description => "AI mood playlists and smart shuffle with a model served by llama-server";
    protected override int DefaultPort => 8080;
    protected override JsonMode Json => JsonMode.JsonObject;
}
