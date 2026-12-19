using CohesiveRP.Core.ComfyUI.Client;

namespace CohesiveRP.Core.ComfyUI.LoadBalancers
{
    public interface IComfyUiLoadBalancer : IDisposable
    {
        /// <returns>Returns a free instance of a comfyUI, which means a comfyUi that is valid and ready to receive a request. Returns null if none are available.</returns>
        Task<IComfyUiClient> GetNextFreeClientAsync(int nbMsToLockClientInstance = 0);
    }
}
