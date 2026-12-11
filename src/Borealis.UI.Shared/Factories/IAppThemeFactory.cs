using Borealis.Models;

namespace Borealis.UI.Shared.Factories;

public interface IAppThemeFactory
{
    ThemeModel CreateFromDirectory(string themeDir);
    ThemeModel CreateFromFile(string filePath, string name, string description);
}