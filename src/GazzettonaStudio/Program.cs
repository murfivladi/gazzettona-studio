using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace GazzettonaStudio;

public static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // установка, удаление и применение обновлений обрабатываются здесь и завершают процесс сами
        VelopackApp.Build().Run();

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }
}
