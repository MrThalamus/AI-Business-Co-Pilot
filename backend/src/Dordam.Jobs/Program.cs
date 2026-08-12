// Background host for work that must not run inside a request: webhook queue draining,
// analytics rollups, batched restock notifications. No jobs are registered yet.
var builder = Host.CreateApplicationBuilder(args);

var host = builder.Build();

host.Run();
