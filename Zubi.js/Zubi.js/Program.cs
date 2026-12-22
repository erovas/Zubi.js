using Zubi.js.Bridge;
using Zubi.js.Helpers;
using Zubi.js.PluginManager;

namespace Zubi.js
{
    internal class Program
    {
        
        private static void Main(string[] args)
        {
            BrowserLauncher.CleanupOrphanTempProfiles();
            MainAsync(args).GetAwaiter().GetResult();
        }

        private static async Task<int> MainAsync(string[] args)
        {
            var config = Config.Load(Path.Combine(App.BaseDirectory, "config.json"));
            var configBrowser = config.Browser;
            var port = Utils.FindFreePort(configBrowser.DebugPort);
            var localOrigin = Utils.GetUrlPort(port);
            var localHost = $"http://127.0.0.1:{port}";
            var srcPath = Utils.ResolveDirectory(configBrowser.Directory);
            var plugins = new Plugins(config.Plugins);
            var session = new SessionStore();
            var tracker = new ConnectionTracker(config.ShutdownSeconds);
            var shutdownTcs = new TaskCompletionSource<bool>();

            tracker.ShutdownRequested += delegate
            {
                shutdownTcs.TrySetResult(true);
            };

            // Hacemos que FileServer acepte conexiones desde localhost o IP local.
            var server = new FileServer($"http://0.0.0.0:{port}/", srcPath, session, plugins, localOrigin);
            var bridge = new WSocket(
                session,
                plugins,
                tracker,
                config.AllowedOrigins.Length > 0 ? [localOrigin, localHost, .. config.AllowedOrigins] : []);

            server.WebSocketHandler = bridge.HandleAsync;

            LiveReloadWatcher? liveReload = null;

            if (configBrowser.LiveReload)
            {
                liveReload = new LiveReloadWatcher(App.BaseDirectory);
                Console.WriteLine("LiveReload activado.");
            }

            server.Start();

            // Abrir navegador como localhost, para que sea como https.
            var url = $"{localHost}/?token={session.MasterToken}&origin={localOrigin}";
            Console.WriteLine($"Servidor:    {localOrigin}");
            Console.WriteLine($"Master:      {session.MasterToken.Substring(0, 12)}…");
            Console.WriteLine($"Abriendo:    {url}");

            BrowserLauncher.Launch(url, configBrowser, srcPath);

            Console.WriteLine("Debug port ready");

            Console.CancelKeyPress += delegate (object? sender, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                shutdownTcs.TrySetResult(true);
            };

            await shutdownTcs.Task;

            Console.WriteLine("Cerrando…");
            liveReload?.Dispose();
            server.Stop();
            return 0;
        }
    }
}