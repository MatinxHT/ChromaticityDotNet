using static ChromaticityDotNet.Model.DataModel;
using static ChromaticityDotNet.Model.StandardChromaticityModel.StandardilluminantClass;

namespace ChromaticityDotNet.Model
{
    /// <summary>Viewing conditions for comparing a pair of reflectance spectra.</summary>
    public sealed class SpectralComparisonOptions
    {
        public StandardObserver Observer { get; set; } = StandardObserver.Degree10;
        /// <summary>Evaluated separately if absent from Illuminants. Never added to the statistics implicitly.</summary>
        public string ReferenceIlluminant { get; set; } = "D65";
        /// <summary>Ordered, unique catalog IDs or names in CustomIlluminants. Case insensitive.</summary>
        public IReadOnlyList<string> Illuminants { get; set; } = new[] { "D65", "FL2", "A", "FL12", "FL11" };
        /// <summary>Named relative lamp SPDs. Names must not shadow catalog IDs.</summary>
        public IReadOnlyDictionary<string, Spectrum> CustomIlluminants { get; set; } = new Dictionary<string, Spectrum>();
        public ComparisonFormula Formula { get; set; } = ComparisonFormula.Ciede2000;
        public CmcParameters Cmc { get; set; } = new CmcParameters();
        public Ciede2000Parameters Ciede2000 { get; set; } = new Ciede2000Parameters();
        /// <summary>Optional inclusive upper bound on the selected four-decimal ΔE.</summary>
        public double? Tolerance { get; set; }
    }

    /// <summary>One lamp's result, or an explanation when its coverage or numerical range is insufficient.</summary>
    public sealed class SpectralComparisonRow
    {
        public string Illuminant { get; }
        public int IlluminantStart { get; }
        public int IlluminantEnd { get; }
        public SpectralColor? Standard { get; }
        public SpectralColor? Sample { get; }
        public ColorComparisonResult? Comparison { get; }
        public double? DeltaE => Comparison?.Evaluation.Overall.DeltaE;
        public bool? Passed => Comparison?.Evaluation.Overall.Acceptance switch
        {
            ColorAcceptanceStatus.WithinTolerance => true,
            ColorAcceptanceStatus.OutsideTolerance => false,
            _ => null
        };
        public string? UnavailableReason { get; }

        internal SpectralComparisonRow(string id, Spectrum light, SpectralColor standard, SpectralColor sample,
            ColorComparisonResult comparison) : this(id, light, null)
        {
            Standard = standard; Sample = sample; Comparison = comparison;
        }

        internal SpectralComparisonRow(string id, Spectrum light, string? reason)
        {
            Illuminant = id; IlluminantStart = light.StartingWavelength;
            IlluminantEnd = light.EndingWavelength; UnavailableReason = reason;
        }
    }

    /// <summary>Multi-illuminant ΔE statistics, not a standardized metamerism index.
    /// Only available rows count. Ties use the first requested illuminant.</summary>
    public sealed class SpectralComparisonResult
    {
        public StandardObserver Observer { get; }
        public ColorComparisonParameters AppliedParameters { get; }
        public SpectralComparisonRow Reference { get; }
        public string ReferenceIlluminant => Reference.Illuminant;
        public double? ReferenceDeltaE => Reference.DeltaE;
        public IReadOnlyList<SpectralComparisonRow> Results { get; }
        public int AvailableCount { get; }
        public int? PassCount { get; }
        /// <summary>Fraction in [0,1]. Null if no tolerance or no available rows.</summary>
        public double? PassRate { get; }
        public double? MinimumDeltaE { get; }
        public double? MaximumDeltaE { get; }
        /// <summary>Arithmetic mean of the reported ΔE values, without further rounding.</summary>
        public double? AverageDeltaE { get; }
        public string? BestIlluminant { get; }
        public string? WorstIlluminant { get; }

        internal SpectralComparisonResult(StandardObserver observer, ColorComparisonParameters parameters,
            SpectralComparisonRow reference, SpectralComparisonRow[] rows)
        {
            Observer = observer; AppliedParameters = parameters; Reference = reference;
            Results = Array.AsReadOnly(rows);
            double total = 0;
            int passed = 0;
            foreach (var row in rows)
            {
                if (row.DeltaE is not double delta) continue;
                if (MinimumDeltaE == null || delta < MinimumDeltaE)
                {
                    MinimumDeltaE = delta;
                    BestIlluminant = row.Illuminant;
                }
                if (MaximumDeltaE == null || delta > MaximumDeltaE)
                {
                    MaximumDeltaE = delta;
                    WorstIlluminant = row.Illuminant;
                }
                AvailableCount++;
                total += delta;
                if (row.Passed == true) passed++;
            }
            if (AvailableCount == 0) return;
            AverageDeltaE = total / AvailableCount;
            if (parameters.AcceptanceTolerance.HasValue)
            {
                PassCount = passed;
                PassRate = (double)passed / AvailableCount;
            }
        }
    }
}
