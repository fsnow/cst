using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

namespace CST.Avalonia.Services.LocalApi
{
    /// <summary>
    /// The lifetime for the local API's embedded web host: it does nothing. The host is a component of the app,
    /// started and stopped by <see cref="LocalApiLifecycle"/>, not the process itself. The default
    /// <c>ConsoleLifetime</c> assumes the opposite, and takes over SIGTERM, SIGINT and SIGQUIT to stop the host
    /// alone, which kept the app running after a SIGTERM with its local API gone. (#1138)
    /// </summary>
    internal sealed class EmbeddedHostLifetime : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
