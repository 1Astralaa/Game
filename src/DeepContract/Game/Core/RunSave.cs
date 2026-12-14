using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// A run in progress, saved at the start of each day so "Continue" can pick it up.
    /// The dive site is rebuilt from its seed; salvage already handed in is listed by id.
    /// </summary>
    public sealed class RunSave
    {
        /// <summary>2: endless sea, salvage ids per region (older saves keep their money but not their handed-in list).</summary>
        public int Version { get; set; } = 2;
        public int SiteSeed { get; set; }
        public int ContractNumber { get; set; }
        public int Quota { get; set; }
        public int DaysTotal { get; set; }
        public int DaysLeft { get; set; }
        public int Deposited { get; set; }
        public string TargetId { get; set; } = "";
        public int TargetsRequired { get; set; }
        public int TargetsDeposited { get; set; }
        public int TargetBonus { get; set; }

        public int Credits { get; set; }
        public int TotalEarned { get; set; }
        public List<string> Owned { get; set; } = new List<string>();
        public List<int> CollectedItemIds { get; set; } = new List<int>();
        public List<SavedTool> Tools { get; set; } = new List<SavedTool>();

        public int ContractsCompleted { get; set; }
        public int DaysDived { get; set; }
        public int Deaths { get; set; }
        public float Deepest { get; set; }
        public string StartedOn { get; set; } = "";
    }

    public sealed class SavedTool
    {
        public string Id { get; set; } = "";
        public float Charge { get; set; }
    }

    /// <summary>A finished run, for the best-runs table.</summary>
    public sealed class RunRecord
    {
        public string Date { get; set; } = "";
        public int Earned { get; set; }
        public int ContractsCompleted { get; set; }
        public int DaysDived { get; set; }
        public int Deepest { get; set; }
        public string Ending { get; set; } = "";
    }

    [JsonSourceGenerationOptions(UseStringEnumConverter = true)]
    [JsonSerializable(typeof(Settings))]
    [JsonSerializable(typeof(RunSave))]
    [JsonSerializable(typeof(List<RunRecord>))]
    internal sealed partial class PersistJsonContext : JsonSerializerContext
    {
    }
}
