var folder = Path.GetFullPath(args.Single());
#if SERVICE_PROBE
using var service = new QueueService(folder);
await service.RunLifecycleAsync();
#else
await ProtectionQueue.RunAsync(folder, CancellationToken.None);
#endif
