// Copyright (c) Richasy. All rights reserved.

using LoopbackManager.Shell;
using LoopbackManager.Shell.Loopback;
using LoopbackManager.Shell.State;
using Sprout;
using Sprout.Backend.D2D;

return SproutApp.CreateBuilder(args)
    .UseApp<App>()
    .UseD2DBackend()
    .UseSingleInstance()
    .ConfigureServices(s => s.AddSingleton(
        _ => new AppStore(new LoopbackService(), new DispatcherQueueScheduler())))
    .Build()
    .Run();
