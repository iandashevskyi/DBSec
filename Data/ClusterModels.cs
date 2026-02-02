using Microsoft.ML.Data;

namespace DBSec.Data
{

    public class ClientFeatureData
    {
        public float ClientId { get; set; }
        public float TotalApps { get; set; }
        public float ApprovalRate { get; set; }
        public float AvgLoanAmount { get; set; }
        public float OverdueCount { get; set; }
        public float TotalPaid { get; set; }
    }

    public class ClusterPrediction
    {
        [ColumnName("PredictedLabel")]
        public uint SelectedClusterId { get; set; }
        
        [ColumnName("Score")]
        public float[] Distance { get; set; }
    }
}