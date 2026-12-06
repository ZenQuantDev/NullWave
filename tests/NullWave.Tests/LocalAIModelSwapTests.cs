using System.Threading.Tasks;
using NullWave.Services.SmartSorting;
using Xunit;

namespace NullWave.Tests;

public class LocalAIModelSwapTests
{
    [Fact]
    public async Task Choosing_a_model_before_any_is_loaded_is_not_a_swap()
    {
        using var ai = new LocalAIService();

        // Cold start: nothing is loaded in Ollama yet, so there is nothing to evict or log as a swap.
        Assert.False(await ai.SwapModelAsync("Startup", "llama3.2:3b", "qwen2.5:1.5b"));
        Assert.False(await ai.SwapModelAsync("Startup", null, "qwen2.5:1.5b"));
    }
}
