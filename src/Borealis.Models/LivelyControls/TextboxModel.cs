using Newtonsoft.Json;

namespace Borealis.Models.LivelyControls
{
    public class TextboxModel : ControlModel
    {
        [JsonProperty("value")]
        public string Value { get; set; }

        public TextboxModel() : base("textbox") { }
    }
}
