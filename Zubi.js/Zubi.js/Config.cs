using Zubi.js.Helpers;

namespace Zubi.js
{
    internal sealed class Config
    {
        /// <summary>
        /// Origenes permitidos, si es vacio, permite cualquier origen.
        /// </summary>
        public string[] AllowedOrigins { get; init; } = [];

        /// <summary>
        /// Tiempo de gracia para cerrar Zubi despues de perder la conexion del WS.
        /// </summary>
        public int ShutdownSeconds { get; init; } = 3;
        public ConfigBrowser Browser { get; init; } = new();
        public ConfigPlugins Plugins { get; init; } = new();

        public static Config Load(string path)
        {
            if (!File.Exists(path)) 
                return new Config();

            try
            {
                return Utils.Deserialize<Config>(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"config.json inválido ({ex.Message}). Usando defaults.");
                return new Config();
            }
        }
    }

    internal sealed class ConfigBrowser
    {
        /// <summary>
        /// Directory sobre el cual se va a servir los archivos del servidor.
        /// </summary>
        public string Directory {  get; init; } = string.Empty;
        /// <summary>
        /// Nombre del browser de preferencia para lanzar.
        /// </summary>
        public string Name { get; init; } = string.Empty;
        /// <summary>
        /// Perfil de lanzamiento del browser (Shared, Named, Temporary)
        /// </summary>
        public ProfileMode Mode { get; init; } = ProfileMode.Named;
        /// <summary>
        /// Estado de la ventana del browser (Normal, Maximized, Fullscreen, Kiosk)
        /// </summary>
        public BrowserState State { get; init; } = BrowserState.Normal;
        /// <summary>
        /// Tema del browser (System, Light, Dark)
        /// </summary>
        public BrowserTheme Theme { get; init; } = BrowserTheme.System;
        /// <summary>
        /// Ancho de la ventana del browser. Por defecto 800.
        /// </summary>
        public int Width { get; init; } = -1;
        /// <summary>
        /// Alto de la ventana del browser. Por defecto 600.
        /// </summary>
        public int Height { get; init; } = -1;
        /// <summary>
        /// Puerto de depuración para el Inspector (DevTools)
        /// </summary>
        public int DebugPort { get; init; } = 0;
        /// <summary>
        /// Recarga automática del browser cuando se modifica los archivos del Directory. 
        /// </summary>
        public bool LiveReload { get; init; } = false;
        /// <summary>
        /// Permitir abrir el inspector al usuario.
        /// </summary>
        public bool AllowInspector { get; init; } = true;
    }

    internal sealed class ConfigPlugins
    {
        /// <summary>
        /// Directory en donde estan los plugins (dlls)
        /// </summary>
        public string Directory { get; init; } = string.Empty;
    }
}