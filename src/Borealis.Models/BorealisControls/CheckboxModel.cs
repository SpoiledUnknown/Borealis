using Newtonsoft.Json;

namespace Borealis.Models.BorealisControls
{
    public class CheckboxModel : ControlModel
    {
        [JsonProperty("value")]
        public bool Value { get; set; }

        public CheckboxModel() : base("checkbox") { }
    }
}
