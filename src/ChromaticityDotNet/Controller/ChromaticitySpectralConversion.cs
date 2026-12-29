using ChromaticityDotNet.Model;
using static ChromaticityDotNet.Model.SpectralCalculations;
using static ChromaticityDotNet.Model.DataModel;
using static ChromaticityDotNet.Model.StandardChromaticityModel.StandardilluminantClass;

namespace ChromaticityDotNet.Controller
{
    public partial class ChromaticityConversion
    {
        /// <summary>Preferred reflection conversion using wavelength-tagged reflectance percentages
        /// and official CIE illuminant/observer data. A perfect reflector has Y = 100.</summary>
        /// <remarks>Linearly interpolates reflectance to 1 nm and sums over its inclusive range.
        /// The complete input range must be covered by both the observer and illuminant;
        /// no extrapolation or silent clipping is performed. Results are rounded to four decimals.</remarks>
        public static CIEXYZ REFToXYZ(Spectrum reflectance, Standardilluminant illuminant, StandardObserver standardObserver)
        {
            return REFToXYZ(reflectance, CieSpectralData.GetIlluminantSpectrum(illuminant), standardObserver);
        }

        /// <summary>Converts reflectance percentages using any illuminant ID in the complete CIE catalog.</summary>
        public static CIEXYZ REFToXYZ(Spectrum reflectance, string illuminantId, StandardObserver standardObserver) =>
            REFToXYZ(reflectance, CieSpectralData.GetIlluminantSpectrum(illuminantId), standardObserver);

        /// <summary>Converts wavelength-tagged reflectance percentages under a supplied relative
        /// illuminant spectrum. Both inputs are linearly interpolated onto a 1 nm grid.</summary>
        /// <remarks>Uses the reflectance's inclusive range, wholly within 360–830 nm and the
        /// illuminant's range. Values must be finite and nonnegative; reflectance above 100% is
        /// accepted. Relative illuminant scale cancels in the Y = 100 reference-white normalization.</remarks>
        public static CIEXYZ REFToXYZ(Spectrum reflectance, Spectrum illuminant, StandardObserver standardObserver)
        {
            ValidateSpectrum(reflectance, nameof(reflectance));
            ValidateSpectrum(illuminant, nameof(illuminant));
            var (xx, yy, zz) = CieSpectralData.GetObserverValues(standardObserver);
            ValidateObserverRange(reflectance, nameof(reflectance));
            var xyz = Integrate(reflectance, null, illuminant, xx, yy, zz).Standard;
            return CreateRoundedXyz(xyz.CIEX, xyz.CIEY, xyz.CIEZ, nameof(reflectance));
        }

        /// <summary>Integrates reflectance percentages and the white over the same inclusive
        /// wavelength range. All coordinates retain double precision.</summary>
        public static SpectralColor REFToColor(Spectrum reflectance, Standardilluminant illuminant, StandardObserver standardObserver) =>
            REFToColor(reflectance, CieSpectralData.GetIlluminantId(illuminant), standardObserver);

        /// <summary>Returns spectral color under a catalog light. The ID is case insensitive.</summary>
        public static SpectralColor REFToColor(Spectrum reflectance, string illuminantId, StandardObserver standardObserver)
        {
            var light = CieSpectralData.GetIlluminantSpectrum(illuminantId, out var id);
            return CalculateColor(reflectance, light, id, standardObserver);
        }

        /// <summary>Returns spectral color under a custom relative SPD. Both spectra are linearly
        /// interpolated to 1 nm. No clipping or extrapolation. White XYZ must be strictly positive.</summary>
        public static SpectralColor REFToColor(Spectrum reflectance, Spectrum illuminant, StandardObserver standardObserver) =>
            CalculateColor(reflectance, illuminant, null, standardObserver);

        private static SpectralColor CalculateColor(Spectrum reflectance, Spectrum illuminant, string? id, StandardObserver observer)
        {
            ValidateReflectance(reflectance, nameof(reflectance));
            ValidateSpectrum(illuminant, nameof(illuminant));
            var (xx, yy, zz) = CieSpectralData.GetObserverValues(observer);
            var result = Integrate(reflectance, null, ScaleLight(illuminant), xx, yy, zz);
            return CreateColor(reflectance, id, observer, result.Standard, result.White);
        }

        internal static void ValidateReflectance(Spectrum spectrum, string name)
        {
            ValidateSpectrum(spectrum, name);
            ValidateObserverRange(spectrum, name);
        }

        // CompareSpectra validates both grids and all custom lamps before processing rows.
        internal static (SpectralColor Standard, SpectralColor Sample) CalculatePair(
            Spectrum standard, Spectrum sample, Spectrum illuminant, string id, StandardObserver observer)
        {
            var (xx, yy, zz) = CieSpectralData.GetObserverValues(observer);
            var result = Integrate(standard, sample, ScaleLight(illuminant), xx, yy, zz);
            return (CreateColor(standard, id, observer, result.Standard, result.White),
                CreateColor(sample, id, observer, result.Sample!, result.White));
        }

        // The relative scale cancels. Keep ordinary inputs unchanged for exact agreement with
        // existing white-point calculations, and rescale extreme SPDs before interpolation.
        private static Spectrum ScaleLight(Spectrum light)
        {
            double peak = light.Spectrums!.Max();
            if (peak == 0 || (peak >= 1e-200 && peak <= 1e200)) return light;
            return new Spectrum
            {
                StartingWavelength = light.StartingWavelength, EndingWavelength = light.EndingWavelength,
                WavelengthInterval = light.WavelengthInterval,
                Spectrums = light.Spectrums!.Select(value => value / peak).ToArray()
            };
        }

        private static SpectralColor CreateColor(Spectrum grid, string? id, StandardObserver observer, CIEXYZ xyz, CIEXYZ white)
        {
            ValidateFinite(xyz.CIEX + 15 * xyz.CIEY + 3 * xyz.CIEZ, nameof(xyz));
            var lab = ToLabUnrounded(xyz, white);
            var luv = ToLuvUnrounded(xyz, white);
            ValidateFinite(luv.CIEL, nameof(xyz));
            ValidateFinite(luv.CIEu, nameof(xyz));
            ValidateFinite(luv.CIEv, nameof(xyz));
            // A flat reflector is neutral by construction. Suppress spurious hue from summation noise.
            var values = grid.Spectrums!;
            if (values.All(value => value == values[0]))
            {
                lab.CIEA = lab.CIEB = 0;
                luv.CIEu = luv.CIEv = 0;
            }
            return new SpectralColor(grid, id, observer, xyz, white, lab, LabToLch(lab), luv);
        }

        private struct TristimulusSum
        {
            private double _x, _y, _z;
            public void Add(double power, double x, double y, double z)
            {
                _x += power * x; _y += power * y; _z += power * z;
            }
            public readonly double Y => _y;
            public readonly CIEXYZ Normalize(double whiteY) => new CIEXYZ
            {
                CIEX = _x / whiteY * 100, CIEY = _y / whiteY * 100, CIEZ = _z / whiteY * 100
            };
        }

        private static (CIEXYZ Standard, CIEXYZ? Sample, CIEXYZ White) Integrate(Spectrum reflectance,
            Spectrum? sample, Spectrum illuminant, double[] xx, double[] yy, double[] zz)
        {
            if (reflectance.StartingWavelength < illuminant.StartingWavelength ||
                reflectance.EndingWavelength > illuminant.EndingWavelength)
                throw new ArgumentException("Illuminant must cover the complete reflectance range.", nameof(illuminant));

            TristimulusSum white = default, standard = default, candidate = default;
            for (int wavelength = reflectance.StartingWavelength; wavelength <= reflectance.EndingWavelength; wavelength++)
            {
                int i = wavelength - 360;
                double light = Interpolate(illuminant, wavelength);
                white.Add(light, xx[i], yy[i], zz[i]);
                standard.Add(light * (Interpolate(reflectance, wavelength) / 100.0), xx[i], yy[i], zz[i]);
                if (sample != null)
                    candidate.Add(light * (Interpolate(sample, wavelength) / 100.0), xx[i], yy[i], zz[i]);
            }
            if (white.Y <= 0 || double.IsInfinity(white.Y) || double.IsNaN(white.Y))
                throw new ArgumentException("Illuminant must produce a positive finite reference luminance over the input range.", nameof(illuminant));
            return (standard.Normalize(white.Y), sample == null ? null : candidate.Normalize(white.Y), white.Normalize(white.Y));
        }

        /// <summary>Returns wavelength-aware, unnormalized SPD sample sums using official CIE
        /// matching functions at the supplied wavelengths.</summary>
        /// <remarks>TODO: Define self-luminous SPD units, wavelength-step weighting and XYZ
        /// normalization. Until then this preserves the legacy sample-sum convention (no delta-lambda
        /// factor, no Y = 100 normalization, no photometric factor). Results depend on sampling interval
        /// and are not absolute photometric XYZ. This method does not resample the SPD.</remarks>
        public static CIEXYZ SPDToXYZ(Spectrum spd, StandardObserver standardObserver)
        {
            ValidateSpectrum(spd, nameof(spd));
            var (xx, yy, zz) = CieSpectralData.GetObserverValues(standardObserver);
            ValidateObserverRange(spd, nameof(spd));
            double x = 0, y = 0, z = 0;
            for (int i = 0; i < spd.Spectrums!.Length; i++)
            {
                int index = spd.StartingWavelength + i * spd.WavelengthInterval - 360;
                x += spd.Spectrums[i] * xx[index];
                y += spd.Spectrums[i] * yy[index];
                z += spd.Spectrums[i] * zz[index];
            }
            return CreateRoundedXyz(x, y, z, nameof(spd));
        }

        private static void ValidateObserverRange(Spectrum spectrum, string paramName)
        {
            if (spectrum.StartingWavelength < 360 || spectrum.EndingWavelength > 830)
                throw new ArgumentOutOfRangeException(paramName, "CIE observer data cover 360–830 nm; select an explicit input range within it.");
        }
    }
}
