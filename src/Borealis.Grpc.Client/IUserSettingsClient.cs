using Borealis.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Borealis.Grpc.Client
{
    public interface IUserSettingsClient
    {
        SettingsModel Settings { get; }
        List<ApplicationRulesModel> AppRules { get; }
        Task SaveAsync<T>();
        void Save<T>();
        Task LoadAsync<T>();
        void Load<T>();
    }
}