using Newtonsoft.Json;

namespace Borealis.Models.BorealisControls
{
    public class LabelModel : ControlModel
    {
        [JsonProperty("value")]
        public string Value { get; set; }

        public LabelModel() : base("label") { }
    }
}
