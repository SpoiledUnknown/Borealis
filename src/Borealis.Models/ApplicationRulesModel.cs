using CommunityToolkit.Mvvm.ComponentModel;
using Borealis.Models.Enums;

namespace Borealis.Models
{
    public partial class ApplicationRulesModel : ObservableObject
    {
        public ApplicationRulesModel(string appName, AppRules rule)
        {
            AppName = appName;
            Rule = rule;
        }

        [ObservableProperty]
        private string appName;

        [ObservableProperty]
        private AppRules rule;
    }
}
