using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// The diver's profile, saved whenever something is banked: research points, gear and
    /// tools, lifetime records, and progress on today's survey (so a reload on the same
    /// day doesn't hand out the same discoveries twice). A new day starts a new survey.
    /// </summary>
    public sealed class RunSave
    {
        public int Version { get; set; } = 5;
        public int Credits { get; set; }
        public int TotalEarned { get; set; }
        public List<string> Owned { get; set; } = new List<string>();
        public List<SavedTool> Tools { get; set; } = new List<SavedTool>();

        public int DaysDived { get; set; }
        public int Deaths { get; set; }
        public float Deepest { get; set; }
        public int Expeditions { get; set; }
        public string StartedOn { get; set; } = "";

        // ---- Today's survey ----
        public string SurveyDate { get; set; } = "";
        public List<int> Scanned { get; set; } = new List<int>();
        public List<int> Logs { get; set; } = new List<int>();
        public List<int> LabsEntered { get; set; } = new List<int>();
        public float SurveyDeepest { get; set; }
        public int ResearchToday { get; set; }
        public int TargetsDeposited { get; set; }
        public List<int> CollectedItemIds { get; set; } = new List<int>();
    }

    public sealed class SavedTool
    {
        public string Id { get; set; } = "";
        public float Charge { get; set; }
    }

    /// <summary>One day's survey, for the survey log on the title screen.</summary>
    public sealed class RunRecord
    {
        public string Date { get; set; } = "";
        public int Survey { get; set; }
        public int Research { get; set; }
        public int Orders { get; set; }
        public int Species { get; set; }
        public int Deepest { get; set; }
        public string Note { get; set; } = "";
    }

    [JsonSourceGenerationOptions(UseStringEnumConverter = true)]
    [JsonSerializable(typeof(Settings))]
    [JsonSerializable(typeof(RunSave))]
    [JsonSerializable(typeof(List<RunRecord>))]
    internal sealed partial class PersistJsonContext : JsonSerializerContext
    {
    }
}
