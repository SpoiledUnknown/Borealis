using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Borealis.Common;
using Borealis.Common.Helpers.Files;
using Borealis.Common.Services;
using Borealis.Models;
using Borealis.UI.WinUI.Extensions;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.Storage.Pickers;

namespace Borealis.UI.Shared.ViewModels
{
    public partial class ShareWallpaperViewModel : ObservableObject
    {
        private readonly LibraryViewModel libraryVm;
        private readonly IFileService fileService;

        public ShareWallpaperViewModel(LibraryViewModel libraryVm,
            IFileService fileService)
        {
            this.libraryVm = libraryVm;
            this.fileService = fileService;
        }

        [ObservableProperty]
        private LibraryModel model;

        private bool canExportFile = true;
        private RelayCommand _exportFileCommand;
        public RelayCommand ExportFileCommand =>
            _exportFileCommand ??= new RelayCommand(async () => await ExportFile(), () => canExportFile);

        private bool canUploadFile = false;
        private RelayCommand _galleryFileUploadCommand;
        public RelayCommand GalleryFileUploadCommand =>
            _galleryFileUploadCommand ??= new RelayCommand(async () => await UploadFile(), () => canUploadFile);

        private bool canCopyLink = false;
        private RelayCommand _copyLinkCommand;
        public RelayCommand CopyLinkCommand =>
           _copyLinkCommand ??= new RelayCommand(async () => await CopyLink(), () => canCopyLink);

        private async Task ExportFile()
        {
            try
            {
                canExportFile = false;
                ExportFileCommand.NotifyCanExecuteChanged();

                var suggestdFileName = Model.Title;
                var file = await fileService.PickSaveFileAsync(suggestdFileName, [("Compressed archive", [".zip"])]);
                if (file != null)
                {
                    await libraryVm.WallpaperExport(Model, file);
                    FileUtil.OpenFolder(file);
                }
            }
            catch (Exception)
            {
                //TODO
            }
            finally
            {
                canExportFile = true;
                ExportFileCommand.NotifyCanExecuteChanged();
            }
        }

        private async Task UploadFile()
        {
            await Task.CompletedTask;
        }

        private async Task CopyLink()
        {
            //TODO
        }
    }
}
