using Borealis.Models;
using Borealis.Models.Enums;
using System.Threading.Tasks;

namespace Borealis.Common.Factories
{
    public interface IWallpaperLibraryFactory
    {
        BorealisInfoModel GetMetadata(string folderPath);
        LibraryModel CreateFromDirectory(string folderPath);
        LibraryModel CreateFromMetadata(BorealisInfoModel metadata);
        BorealisInfoModel CreateWallpaperPackage(string filePath, string destDirectory, WallpaperType type, string arguments = null);
        Task<BorealisInfoModel> CreateMediaWallpaperPackageAsync(string filePath, string destDirectory, bool copyFileToDest);
        Task ConvertAbsoluteToRelativePathAsync(BorealisInfoModel metadata, string folderPath);
    }
}