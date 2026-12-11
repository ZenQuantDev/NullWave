using NullWave.Services;
using NullWave.Services.Plugins;

namespace NullWave.ViewModels;

/// <summary>One plugin that is in a plugin folder but not running.</summary>
public sealed class PluginProblemViewModel(PluginLoadFailure failure)
{
    public PluginLoadFailure Failure { get; } = failure;
    public string Name => Failure.Name;
    public string Folder => Failure.Dir;
    public bool CanReview => Failure.Reason == "Approval";
    public string Reason => string.Format(LocalizationService.Instance["Plugin_Problem_" + Failure.Reason], Failure.Detail);
}
