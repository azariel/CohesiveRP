using CohesiveRP.Common.Configuration;
using CohesiveRP.Core.ComfyUI.Client;
using CohesiveRP.Core.Services;
using CohesiveRP.Storage.DataAccessLayer.Settings;

namespace CohesiveRP.Core.ComfyUI.LoadBalancers
{
    public class ComfyUiLoadBalancer : IComfyUiLoadBalancer
    {
        private List<ComfyUiClient> clients = new List<ComfyUiClient>();

        private List<ComfyUiClient> ComfyUiClients = new();

        public ComfyUiLoadBalancer(IStorageService storageService)
        {
            GlobalSettingsDbModel config = storageService.GetGlobalSettingsAsync().Result;

            if (config == null)
            {
                throw new Exception($"GlobalSettings can't be empty. Something went wrong.");
            }

            var comfyUiServerUrls = config.ComfyUiSettings?.ComfyUIServerUrls;

            if (comfyUiServerUrls == null)
            {
                throw new Exception($"GlobalSettings.ComfyUIServerUrls can't be empty. Something went wrong.");
            }

            // create proper clients for every urls that replies
            foreach (string url in comfyUiServerUrls)
            {
                var newClient = new ComfyUiClient(new ComfyUiEndpointConfig
                {
                    BaseUrl = url,
                    ExecutionTimeoutMinutes = config.ComfyUiSettings?.ExecutionTimeoutMinutes ?? 15,
                });

                var cancellationToken = new CancellationTokenSource(new TimeSpan(0, 0, 5)).Token;

                // Connect
                try
                {
                    newClient.ConnectAsync(cancellationToken, false).Wait();
                } catch (Exception)
                {
                    // Ignore all unavailable servers
                    continue;
                }

                // test the client
                var available = newClient.IsAvailableAsync(cancellationToken).Result;

                if (available)
                    ComfyUiClients.Add(newClient);
            }
        }

        public void Dispose()
        {
            if (clients == null || clients.Count <= 0)
            {
                return;
            }

            foreach (ComfyUiClient client in clients)
            {
                client?.Dispose();
            }
        }

        public async Task<IComfyUiClient> GetNextFreeClientAsync(int nbMsToLockClientInstance = 0)
        {
            if (ComfyUiClients == null || ComfyUiClients.Count <= 0)
            {
                return null;
            }

            // Check every clients one by one, poking them to see if they're available or not
            foreach (var client in ComfyUiClients)
            {
                var cancellationToken = new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token;
                bool available = await client.IsAvailableAsync(cancellationToken);

                if (available)
                {
                    if (nbMsToLockClientInstance > 0)
                        client.LockClient(DateTime.UtcNow.AddMilliseconds(nbMsToLockClientInstance));

                    return client;
                }
            }

            return null;
        }
    }
}
