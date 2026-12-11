using System;

namespace Borealis.Common.Services
{
    public interface IDispatcherService
    {
        bool TryEnqueue(Action action);
    }
}
