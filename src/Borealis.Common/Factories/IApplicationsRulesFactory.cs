using Borealis.Models;
using Borealis.Models.Enums;

namespace Borealis.Common.Factories
{
    public interface IApplicationsRulesFactory
    {
        ApplicationRulesModel CreateAppPauseRule(string appPath, AppRules rule);

        AppMusicExclusionRuleModel CreateAppMusicExclusionRule(string appPath);
    }
}