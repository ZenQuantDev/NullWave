// Many tests share app-wide state (language, Application.Current, the dispatcher, the hardware cache).
// Run in parallel, a different one failed on Linux CI each time.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
