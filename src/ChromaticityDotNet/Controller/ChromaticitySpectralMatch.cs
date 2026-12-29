using ChromaticityDotNet.Model;
using static ChromaticityDotNet.Model.DataModel;

namespace ChromaticityDotNet.Controller
{
    public partial class ChromaticityMatch
    {
        /// <summary>Compares two reflectance spectra (percent) under each requested light.
        /// The two spectra must use the same wavelength grid. Each pair shares its own
        /// integrated white. Differences are sample minus standard.</summary>
        /// <remarks>Invalid inputs and unknown IDs throw. An individual lamp with insufficient
        /// coverage, unusable white or numerical overflow returns an unavailable row instead.</remarks>
        public static SpectralComparisonResult CompareSpectra(Spectrum standard, Spectrum sample,
            SpectralComparisonOptions? options = null)
        {
            ChromaticityConversion.ValidateReflectance(standard, nameof(standard));
            ChromaticityConversion.ValidateReflectance(sample, nameof(sample));
            if (standard.StartingWavelength != sample.StartingWavelength ||
                standard.EndingWavelength != sample.EndingWavelength ||
                standard.WavelengthInterval != sample.WavelengthInterval)
                throw new ArgumentException("Both reflectance spectra must use the same wavelength grid.", nameof(sample));

            options ??= new SpectralComparisonOptions();
            var observer = options.Observer;
            CieSpectralData.GetObserverValues(observer);
            var parameters = new ColorComparisonParameters(new ColorComparisonOptions
            {
                Cmc = options.Cmc, Ciede2000 = options.Ciede2000,
                Evaluation = new ColorEvaluationOptions { Formula = options.Formula, AcceptanceTolerance = options.Tolerance }
            });
            var lamps = new Dictionary<string, (string Id, Spectrum Light)>(StringComparer.OrdinalIgnoreCase);
            if (options.CustomIlluminants is null) throw new ArgumentNullException(nameof(options.CustomIlluminants));
            foreach (var pair in options.CustomIlluminants)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || lamps.ContainsKey(pair.Key) ||
                    CieSpectralData.Illuminants.Any(info => StringComparer.OrdinalIgnoreCase.Equals(info.Id, pair.Key)))
                    throw new ArgumentException("Custom lamp names must be unique and distinct from catalog IDs.", nameof(options.CustomIlluminants));
                SpectralCalculations.ValidateSpectrum(pair.Value, nameof(options.CustomIlluminants));
                lamps.Add(pair.Key, (pair.Key, pair.Value));
            }

            (string Id, Spectrum Light) Resolve(string name)
            {
                if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An illuminant ID is required.", nameof(options));
                if (lamps.TryGetValue(name, out var lamp)) return lamp;
                var light = CieSpectralData.GetIlluminantSpectrum(name, out var id);
                return (id, light);
            }

            if (options.Illuminants is null || options.Illuminants.Count == 0 ||
                options.Illuminants.Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Illuminants.Count)
                throw new ArgumentException("Specify at least one illuminant and no duplicates.", nameof(options.Illuminants));

            SpectralComparisonRow Evaluate((string Id, Spectrum Light) lamp)
            {
                var (id, light) = lamp;
                if (standard.StartingWavelength < light.StartingWavelength || standard.EndingWavelength > light.EndingWavelength)
                    return new SpectralComparisonRow(id, light, $"Illuminant covers only {light.StartingWavelength}–{light.EndingWavelength} nm.");
                try
                {
                    var pair = ChromaticityConversion.CalculatePair(standard, sample, light, id, observer);
                    var comparison = CompareColorsCore(pair.Standard.Lab, pair.Sample.Lab, parameters);
                    return new SpectralComparisonRow(id, light, pair.Standard, pair.Sample, comparison);
                }
                catch (Exception error) when (error is ArgumentException or ArithmeticException)
                {
                    return new SpectralComparisonRow(id, light, error.Message);
                }
            }

            var rows = options.Illuminants.Select(Resolve).Select(Evaluate).ToArray();
            var reference = rows.FirstOrDefault(row =>
                StringComparer.OrdinalIgnoreCase.Equals(row.Illuminant, options.ReferenceIlluminant))
                ?? Evaluate(Resolve(options.ReferenceIlluminant));
            return new SpectralComparisonResult(observer, parameters, reference, rows);
        }
    }
}
