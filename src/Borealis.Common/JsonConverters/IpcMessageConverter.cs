using System;
using Borealis.Models.Message;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Borealis.Common.JsonConverters
{
    public class IpcMessageConverter : JsonConverter
    {
        public override bool CanConvert(Type objectType)
        {
            return objectType == typeof(IpcMessage);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            JObject jo = JObject.Load(reader);
            return (MessageType)jo["Type"].Value<int>() switch
            {
                MessageType.cmd_reload => jo.ToObject<BorealisReloadCmd>(serializer),
                MessageType.cmd_close => jo.ToObject<BorealisCloseCmd>(serializer),
                MessageType.cmd_screenshot => jo.ToObject<BorealisScreenshotCmd>(serializer),
                MessageType.cmd_suspend => jo.ToObject<BorealisSuspendCmd>(serializer),
                MessageType.cmd_resume => jo.ToObject<BorealisResumeCmd>(serializer),
                MessageType.cmd_volume => jo.ToObject<BorealisVolumeCmd>(serializer),
                MessageType.lsp_perfcntr => jo.ToObject<BorealisSystemInformation>(serializer),
                MessageType.lsp_nowplaying => jo.ToObject<BorealisSystemNowPlaying>(serializer),
                MessageType.lp_slider => jo.ToObject<BorealisSlider>(serializer),
                MessageType.lp_textbox => jo.ToObject<BorealisTextBox>(serializer),
                MessageType.lp_dropdown => jo.ToObject<BorealisDropdown>(serializer),
                MessageType.lp_fdropdown => jo.ToObject<BorealisFolderDropdown>(serializer),
                MessageType.lp_button => jo.ToObject<BorealisButton>(serializer),
                MessageType.lp_cpicker => jo.ToObject<BorealisColorPicker>(serializer),
                MessageType.lp_chekbox => jo.ToObject<BorealisCheckbox>(serializer),
                MessageType.msg_console => jo.ToObject<BorealisMessageConsole>(serializer),
                MessageType.msg_hwnd => jo.ToObject<BorealisMessageHwnd>(serializer),
                MessageType.msg_screenshot => jo.ToObject<BorealisMessageScreenshot>(serializer),
                MessageType.msg_wploaded => jo.ToObject<BorealisMessageWallpaperLoaded>(serializer),
                MessageType.lp_dropdown_scaler => jo.ToObject<BorealisDropdownScaler>(serializer),
                _ => null,
            };
        }

        public override bool CanWrite
        {
            get { return false; }
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            throw new NotImplementedException();
        }
    }
}
