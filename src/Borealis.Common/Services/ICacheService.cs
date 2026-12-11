using System;
using System.Threading.Tasks;

namespace Borealis.Common.Services
{
    public interface ICacheService
    {
        Task<string> GetFileFromCacheAsync(Uri uri, bool throwException = false);
        void RemoveExpired();
    }
}