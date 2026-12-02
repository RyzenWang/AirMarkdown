using Xunit;

// The headless platform, the shared dispatcher and the static hover-tip overlay are
// process-wide, so UI tests must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
