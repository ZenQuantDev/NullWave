using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } } // records on .NET Framework

namespace NullWave.Taskbar
{
    /// <summary>Started by NullWave with its process id. Reads states from its input, writes clicks to its output, ends when the input closes.</summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            uint.TryParse(args.FirstOrDefault(), out var nullWave);
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; // so small that waking the graphics card costs more than it saves
            var player = new TaskbarWindow(nullWave);
            var ui = Dispatcher.CurrentDispatcher;
            // Waiting for the next line blocks, so it has its own thread; everything that is seen happens on this one.
            new Thread(() =>
            {
                try
                {
                    var json = new DataContractJsonSerializer(typeof(PlayerState));
                    using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
                    while (input.ReadLine() is { } line)
                    {
                        using var bytes = new MemoryStream(Encoding.UTF8.GetBytes(line));
                        var state = (PlayerState)json.ReadObject(bytes);
                        ui.BeginInvoke(() => player.Show(state));
                    }
                }
                catch (Exception ex) when (ex is IOException or SerializationException) { Console.Error.WriteLine(ex.Message); }
                // NullWave is gone. Take the window away first; do not wait long for it.
                ui.BeginInvoke(player.Remove).Wait(TimeSpan.FromSeconds(1));
                Environment.Exit(0);
            }) { IsBackground = true }.Start();
            Dispatcher.Run();
        }
    }
}
