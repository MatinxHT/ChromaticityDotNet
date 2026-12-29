using ChromaticityDotNet.Model;
using static ChromaticityDotNet.Model.DataModel;
using static ChromaticityDotNet.Model.StandardChromaticityModel;
using static ChromaticityDotNet.Model.StandardChromaticityModel.StandardilluminantClass;

namespace ChromaticityDotNet.Controller
{
    /// <summary>
    /// For color conversion
    /// </summary>
    public partial class ChromaticityConversion
    {
        private const double CieEpsilon = 216.0 / 24389.0;
        private const double CieKappa = 24389.0 / 27.0;

        /// <summary>Converts gamma-encoded 8-bit sRGB to HSL without intermediate rounding.</summary>
        /// <returns>H in [0, 360) degrees; S and L in [0, 1]. Gray uses H = 0 as a placeholder.</returns>
        public static CIEHSL RGBToHSL(CIERGB rgbColor)
        {
            var (hue, minimum, maximum) = RgbHueAndRange(rgbColor);
            double lightness = (maximum + minimum) / 2;
            double delta = maximum - minimum;
            return new CIEHSL
            {
                H = hue,
                S = delta == 0 ? 0 : Math.Min(1, delta / (1 - Math.Abs(2 * lightness - 1))),
                L = lightness
            };
        }

        /// <summary>Converts gamma-encoded 8-bit sRGB to HSV without intermediate rounding.</summary>
        /// <returns>H in [0, 360) degrees; S and V in [0, 1]. Gray uses H = 0 as a placeholder.</returns>
        public static CIEHSV RGBToHSV(CIERGB rgbColor)
        {
            var (hue, minimum, maximum) = RgbHueAndRange(rgbColor);
            return new CIEHSV
            {
                H = hue,
                S = maximum == 0 ? 0 : (maximum - minimum) / maximum,
                V = maximum
            };
        }

        /// <summary>Formats 8-bit sRGB as an uppercase #RRGGBB string.</summary>
        public static string RGBToHex(CIERGB rgbColor)
        {
            if (rgbColor is null) throw new ArgumentNullException(nameof(rgbColor));
            return $"#{rgbColor.redValue:X2}{rgbColor.greenValue:X2}{rgbColor.blueValue:X2}";
        }

        private static (double Hue, double Minimum, double Maximum) RgbHueAndRange(CIERGB rgbColor)
        {
            if (rgbColor is null) throw new ArgumentNullException(nameof(rgbColor));
            double red = rgbColor.redValue / 255.0;
            double green = rgbColor.greenValue / 255.0;
            double blue = rgbColor.blueValue / 255.0;
            double maximum = Math.Max(red, Math.Max(green, blue));
            double minimum = Math.Min(red, Math.Min(green, blue));
            double delta = maximum - minimum;
            if (delta == 0) return (0, minimum, maximum);
            double sector = maximum == red ? (green - blue) / delta
                : maximum == green ? (blue - red) / delta + 2
                : (red - green) / delta + 4;
            double hue = sector * 60;
            return (hue < 0 ? hue + 360 : hue, minimum, maximum);
        }

        #region From Ref to ...

        /// <summary>Computes unnormalized XYZ from a self-luminous spectrum using the original 31-point observer tables.</summary>
        /// <param name="SPD">Exactly 31 finite, nonnegative samples from 400 to 700 nm in 10 nm steps.</param>
        /// <param name="standardObserver">The 2° or 10° standard observer.</param>
        /// <returns>Weighted sums rounded to four decimals, without wavelength-step weighting or Y normalization.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="SPD"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The observer is unknown.</exception>
        /// <exception cref="ArgumentException">The sample count is incorrect, a sample is negative or nonfinite,
        /// or the weighted sum overflows.</exception>
        public static CIEXYZ SPDToXYZ(double[] SPD, StandardObserver standardObserver)
        {
            ValidateLegacySamples(SPD, nameof(SPD));
            var (xx, yy, zz) = LegacyObserverValues(standardObserver);
            double x = 0, y = 0, z = 0;
            for (int i = 0; i < SPD.Length; i++)
            {
                x += SPD[i] * xx[i];
                y += SPD[i] * yy[i];
                z += SPD[i] * zz[i];
            }
            return CreateRoundedXyz(x, y, z, nameof(SPD));
        }

        /// <summary>Converts reflectance percentages to XYZ using the original 31-point observer tables.</summary>
        /// <param name="REFDATA">Exactly 31 finite, nonnegative percentages from 400 to 700 nm in 10 nm steps.
        /// Values above 100 are allowed.</param>
        /// <param name="illuminant">The standard illuminant used to weight the reflectance.</param>
        /// <param name="standardObserver">The 2° or 10° standard observer.</param>
        /// <returns>XYZ rounded to four decimals, with Y = 100 for a perfect reflector.</returns>
        /// <remarks>The perfect-reflector XYZ can differ from the full-spectrum white.
        /// Prefer the Spectrum overload for wavelength-aware calculations.</remarks>
        /// <exception cref="ArgumentNullException"><paramref name="REFDATA"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The illuminant or observer is unknown.</exception>
        /// <exception cref="ArgumentException">The sample count is incorrect, a sample is negative or nonfinite,
        /// or the calculation overflows.</exception>
        public static CIEXYZ REFToXYZ(double[] REFDATA, Standardilluminant illuminant, StandardObserver standardObserver)
        {
            ValidateLegacySamples(REFDATA, nameof(REFDATA));
            var (xx, yy, zz) = LegacyObserverValues(standardObserver);
            var light = CieStandardIlluminant.Get(illuminant).Samples;
            double x = 0, y = 0, z = 0, whiteY = 0;
            for (int i = 0; i < REFDATA.Length; i++)
            {
                double fraction = REFDATA[i] * 0.01;
                x += xx[i] * fraction * light[i];
                y += yy[i] * fraction * light[i];
                z += zz[i] * fraction * light[i];
                whiteY += yy[i] * light[i];
            }
            double scale = 100.0 / whiteY;
            return CreateRoundedXyz(x * scale, y * scale, z * scale, nameof(REFDATA));
        }

        private static void ValidateLegacySamples(double[] samples, string paramName)
        {
            if (samples is null) throw new ArgumentNullException(paramName);
            if (samples.Length != 31)
                throw new ArgumentException("Expected exactly 31 samples at 400–700 nm in 10 nm steps.", paramName);
            SpectralCalculations.ValidateSamples(samples, paramName);
        }

        // Keep private copies of the original rounded tables. Public CIEConstant getters
        // return fresh mutable spectra and must remain independent of the calculations.
        private static readonly (double[], double[], double[]) Legacy2 =
            (CIEConstant.XX_2.Spectrums!, CIEConstant.YY_2.Spectrums!, CIEConstant.ZZ_2.Spectrums!);
        private static readonly (double[], double[], double[]) Legacy10 =
            (CIEConstant.XX_10.Spectrums!, CIEConstant.YY_10.Spectrums!, CIEConstant.ZZ_10.Spectrums!);

        private static (double[], double[], double[]) LegacyObserverValues(StandardObserver standardObserver) =>
            standardObserver switch
            {
                StandardObserver.Degree2 => Legacy2,
                StandardObserver.Degree10 => Legacy10,
                _ => throw new ArgumentOutOfRangeException(nameof(standardObserver))
            };

        #endregion

        #region From XYZ to ...
        /// <summary>
        /// Converts CIE XYZ (reference white Y = 100) to CIE Lab and derived chroma/hue.
        /// </summary>
        /// <param name="XYZ">CIEXYZ color</param>
        /// <param name="illuminant">Reference illuminant used for the XYZ values.</param>
        /// <param name="observer">Standard observer used for the XYZ values.</param>
        /// <returns>CIE Lab color</returns>
        public static CIELAB XYZToLab(CIEXYZ XYZ, Standardilluminant illuminant, StandardObserver observer)
            => XYZToLab(XYZ, GetConversionWhitePoint(illuminant, observer));

        /// <summary>Converts XYZ to Lab using a white integrated from a CIE catalog illuminant.</summary>
        public static CIELAB XYZToLab(CIEXYZ XYZ, string illuminantId, StandardObserver observer)
            => XYZToLab(XYZ, ChromaticityMatch.GetStandardWhitePoint(illuminantId, observer));

        /// <summary>Converts XYZ to Lab using an explicit reference white on the same XYZ scale.</summary>
        public static CIELAB XYZToLab(CIEXYZ XYZ, CIEXYZ whitePoint)
        {
            var result = ToLabUnrounded(XYZ, whitePoint);
            result.CIEL = NumericPrecision.Round(result.CIEL);
            result.CIEA = NumericPrecision.Round(result.CIEA);
            result.CIEB = NumericPrecision.Round(result.CIEB);
            return result;
        }

        private static CIELAB ToLabUnrounded(CIEXYZ XYZ, CIEXYZ whitePoint)
        {
            ValidateXyzInput(XYZ, nameof(XYZ));
            CIEXYZ WhitePoint = ValidateWhitePoint(whitePoint);

            double temX = LabFunction(XYZ.CIEX / WhitePoint.CIEX);
            double temY = LabFunction(XYZ.CIEY / WhitePoint.CIEY);
            double temZ = LabFunction(XYZ.CIEZ / WhitePoint.CIEZ);
            double L = 116.0 * temY - 16.0;
            double a = 500.0 * (temX - temY);
            double b = 200.0 * (temY - temZ);

            if (L < 0) L = 0.00;

            return new CIELAB(L, a, b);
        }

        /// <summary>
        /// Converts CIE XYZ to xyY. The chromaticity of black is undefined.
        /// </summary>
        /// <param name="XYZ">CIEXYZ color</param>
        /// <returns>CIE xyY color</returns>
        public static CIExyY XYZToxyY(CIEXYZ XYZ)
        {
            double total = XYZ.CIEX + XYZ.CIEY + XYZ.CIEZ;
            return new CIExyY()
            {
                CIEx = NumericPrecision.Round(XYZ.CIEX / total),
                CIEy = NumericPrecision.Round(XYZ.CIEY / total),
                CIEY = NumericPrecision.Round(XYZ.CIEY)
            };
        }

        /// <summary>
        /// Convert CIE XYZ to CIE 1976 L*u*v*
        /// </summary>
        /// <param name="XYZ">CIEXYZ color</param>
        /// <param name="illuminant">Reference illuminant used for the XYZ values.</param>
        /// <param name="observer">Standard observer used for the XYZ values.</param>
        /// <returns>CIE 1976 L*u*v* color</returns>
        public static CIELuv XYZToLuv(CIEXYZ XYZ, Standardilluminant illuminant, StandardObserver observer)
            => XYZToLuv(XYZ, GetConversionWhitePoint(illuminant, observer));

        /// <summary>Converts XYZ to Luv using a white integrated from a CIE catalog illuminant.</summary>
        public static CIELuv XYZToLuv(CIEXYZ XYZ, string illuminantId, StandardObserver observer)
            => XYZToLuv(XYZ, ChromaticityMatch.GetStandardWhitePoint(illuminantId, observer));

        /// <summary>Converts XYZ to Luv using an explicit reference white on the same XYZ scale.</summary>
        public static CIELuv XYZToLuv(CIEXYZ XYZ, CIEXYZ whitePoint)
        {
            var result = ToLuvUnrounded(XYZ, whitePoint);
            result.CIEL = NumericPrecision.Round(result.CIEL);
            result.CIEu = NumericPrecision.Round(result.CIEu);
            result.CIEv = NumericPrecision.Round(result.CIEv);
            return result;
        }

        private static CIELuv ToLuvUnrounded(CIEXYZ XYZ, CIEXYZ whitePoint)
        {
            ValidateXyzInput(XYZ, nameof(XYZ));
            CIEXYZ WhitePoint = ValidateWhitePoint(whitePoint);

            // Black has no chromaticity, but its L*u*v* coordinates are all zero.
            if (XYZ.CIEX == 0.0 && XYZ.CIEY == 0.0 && XYZ.CIEZ == 0.0)
                return new CIELuv();

            double yr = XYZ.CIEY / WhitePoint.CIEY;
            double upai = (4 * XYZ.CIEX) / (XYZ.CIEX + 15 * XYZ.CIEY + 3 * XYZ.CIEZ);
            double vpai = (9 * XYZ.CIEY) / (XYZ.CIEX + 15 * XYZ.CIEY + 3 * XYZ.CIEZ);

            double ur = (4 * WhitePoint.CIEX) / (WhitePoint.CIEX + 15 * WhitePoint.CIEY + 3 * WhitePoint.CIEZ);
            double vr = (9 * WhitePoint.CIEY) / (WhitePoint.CIEX + 15 * WhitePoint.CIEY + 3 * WhitePoint.CIEZ);

            double L;
            if (yr > CieEpsilon)
            {
                L = (116 * Math.Pow(yr, 1.0 / 3.0)) - 16;
            }
            else
            {
                L = CieKappa * yr;
            }

            return new CIELuv { CIEL = L, CIEu = 13 * L * (upai - ur), CIEv = 13 * L * (vpai - vr) };
        }

        /// <summary>
        /// Converts D65 CIE XYZ (reference white Y = 100) to 8-bit sRGB, clipping to its gamut.
        /// </summary>
        /// <param name="xyzColor">D65 XYZ values; no chromatic adaptation is performed.</param>
        /// <returns>Gamma-encoded sRGB channels in the range 0 to 255.</returns>
        public static CIERGB XYZToRGB(CIEXYZ xyzColor)
        {
            double X = xyzColor.CIEX;
            double Y = xyzColor.CIEY;
            double Z = xyzColor.CIEZ;

            // The sRGB matrix expects D65 XYZ normalized to the 0-1 range.
            X /= 100.0;
            Y /= 100.0;
            Z /= 100.0;

            // W3C CSS Color 4 matrices use the sRGB D65 white (x=0.3127, y=0.3290).
            // This is the inverse of the matrix in RGBToXYZ.
            double R = (12831.0 / 3959.0) * X - (329.0 / 214.0) * Y - (1974.0 / 3959.0) * Z;
            double G = -(851781.0 / 878810.0) * X + (1648619.0 / 878810.0) * Y + (36519.0 / 878810.0) * Z;
            double B = (705.0 / 12673.0) * X - (2585.0 / 12673.0) * Y + (705.0 / 667.0) * Z;

            R = Math.Min(Math.Max(R, 0.0), 1.0);
            G = Math.Min(Math.Max(G, 0.0), 1.0);
            B = Math.Min(Math.Max(B, 0.0), 1.0);

            static double GammaCorrection(double value)
            {
                return value <= 0.0031308 ? 12.92 * value : 1.055 * Math.Pow(value, 1.0 / 2.4) - 0.055;
            }

            R = GammaCorrection(R);
            G = GammaCorrection(G);
            B = GammaCorrection(B);

            // Convert to 8-bit integer (0-255 range)
            int rInt = (int)Math.Round(R * 255, MidpointRounding.AwayFromZero);
            int gInt = (int)Math.Round(G * 255, MidpointRounding.AwayFromZero);
            int bInt = (int)Math.Round(B * 255, MidpointRounding.AwayFromZero);

            //set limit
            rInt = Math.Min(rInt, 255);
            gInt = Math.Min(gInt, 255);
            bInt = Math.Min(bInt, 255);

            rInt = Math.Max(rInt, 0);
            gInt = Math.Max(gInt, 0);
            bInt = Math.Max(bInt, 0);

            byte redValue = (byte)rInt;
            byte greenValue = (byte)gInt;
            byte blueValue = (byte)bInt;

            return new CIERGB()
            {
                redValue = redValue,
                greenValue = greenValue,
                blueValue = blueValue,
            };

        }

        #endregion

        #region From Lab to ...

        /// <summary>Converts Lab to LCh directly from L*, a*, b*, retaining double precision.</summary>
        /// <remarks>Requires finite coordinates and nonnegative L*. L* above 100 is allowed.
        /// Ignores the rounded C/H properties of CIELAB. Zero chroma has no defined hue;
        /// its returned hue is zero as a placeholder.</remarks>
        public static CIELCH LabToLch(CIELAB labColor)
        {
            if (labColor is null) throw new ArgumentNullException(nameof(labColor));
            ValidateLightness(labColor.CIEL, nameof(labColor));
            var polar = LabPolarCoordinates.Calculate(labColor.CIEA, labColor.CIEB, nameof(labColor));
            return new CIELCH(labColor.CIEL, polar.Chroma, polar.Hue);
        }

        #endregion

        #region To XYZ

        /// <summary>
        /// Converts CIE Lab to CIE XYZ using the selected reference white.
        /// </summary>
        /// <param name="labColor">Finite L*, a*, b* coordinates with L* greater than or equal to zero. Derived C/h are ignored.</param>
        /// <param name="illuminant">Reference illuminant of the Lab color.</param>
        /// <param name="observer">Standard observer of the Lab color.</param>
        /// <returns>XYZ with reference white Y = 100, rounded to four decimal places away from zero at midpoints.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="labColor"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate is non-finite, L* is negative, or an enum value is undefined.</exception>
        /// <exception cref="ArgumentException">The coordinates overflow the finite XYZ range.</exception>
        /// <remarks>Intermediate values retain full precision. Extended colors are not clipped; L* above 100 is allowed.</remarks>
        public static CIEXYZ LabToXYZ(CIELAB labColor, Standardilluminant illuminant, StandardObserver observer)
            => LabToXYZ(labColor, GetConversionWhitePoint(illuminant, observer));

        /// <summary>Converts Lab to XYZ using a white integrated from a CIE catalog illuminant.</summary>
        public static CIEXYZ LabToXYZ(CIELAB labColor, string illuminantId, StandardObserver observer)
            => LabToXYZ(labColor, ChromaticityMatch.GetStandardWhitePoint(illuminantId, observer));

        /// <summary>Converts Lab to XYZ using an explicit positive, finite reference white.</summary>
        public static CIEXYZ LabToXYZ(CIELAB labColor, CIEXYZ whitePoint)
        {
            if (labColor is null)
                throw new ArgumentNullException(nameof(labColor));

            ValidateLightness(labColor.CIEL, nameof(labColor));
            ValidateFinite(labColor.CIEA, nameof(labColor));
            ValidateFinite(labColor.CIEB, nameof(labColor));
            ValidateWhitePoint(whitePoint);

            double fy = (labColor.CIEL + 16.0) / 116.0;
            double fx = fy + labColor.CIEA / 500.0;
            double fz = fy - labColor.CIEB / 200.0;

            return CreateRoundedXyz(
                whitePoint.CIEX * InverseLabFunction(fx),
                whitePoint.CIEY * RelativeLuminance(labColor.CIEL),
                whitePoint.CIEZ * InverseLabFunction(fz),
                nameof(labColor));
        }

        /// <summary>
        /// Converts 8-bit, gamma-encoded sRGB to D65 CIE XYZ.
        /// </summary>
        /// <param name="rgbColor">sRGB channels in the range 0 to 255.</param>
        /// <returns>XYZ with reference white Y = 100, rounded to four decimal places away from zero at midpoints.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="rgbColor"/> is null.</exception>
        /// <remarks>Uses the sRGB D65 white (x=0.3127, y=0.3290). No chromatic adaptation is performed.</remarks>
        public static CIEXYZ RGBToXYZ(CIERGB rgbColor)
        {
            if (rgbColor is null)
                throw new ArgumentNullException(nameof(rgbColor));

            static double DecodeSrgb(byte channel)
            {
                double value = channel / 255.0;
                return value <= 0.04045
                    ? value / 12.92
                    : Math.Pow((value + 0.055) / 1.055, 2.4);
            }

            double r = DecodeSrgb(rgbColor.redValue);
            double g = DecodeSrgb(rgbColor.greenValue);
            double b = DecodeSrgb(rgbColor.blueValue);

            // Rational coefficients from W3C CSS Color 4, scaled from Y=1 to Y=100.
            return CreateRoundedXyz(
                100.0 * ((506752.0 / 1228815.0) * r + (87881.0 / 245763.0) * g + (12673.0 / 70218.0) * b),
                100.0 * ((87098.0 / 409605.0) * r + (175762.0 / 245763.0) * g + (12673.0 / 175545.0) * b),
                100.0 * ((7918.0 / 409605.0) * r + (87881.0 / 737289.0) * g + (1001167.0 / 1053270.0) * b),
                nameof(rgbColor));
        }

        /// <summary>
        /// Converts CIE 1976 L*u*v* to CIE XYZ using the selected reference white.
        /// </summary>
        /// <param name="luvColor">Finite L*, u*, v* coordinates with L* greater than or equal to zero.</param>
        /// <param name="illuminant">Reference illuminant of the Luv color.</param>
        /// <param name="observer">Standard observer of the Luv color.</param>
        /// <returns>XYZ with reference white Y = 100, rounded to four decimal places away from zero at midpoints.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="luvColor"/> is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate is non-finite, L* is negative, or an enum value is undefined.</exception>
        /// <exception cref="ArgumentException">L*=0 has nonzero u*/v*, reconstructed v' is nonpositive, or XYZ overflows.</exception>
        /// <remarks>Luv(0,0,0) maps to black. L* above 100 is allowed; output XYZ is not clipped.</remarks>
        public static CIEXYZ LuvToXYZ(CIELuv luvColor, Standardilluminant illuminant, StandardObserver observer)
            => LuvToXYZ(luvColor, GetConversionWhitePoint(illuminant, observer));

        /// <summary>Converts Luv to XYZ using a white integrated from a CIE catalog illuminant.</summary>
        public static CIEXYZ LuvToXYZ(CIELuv luvColor, string illuminantId, StandardObserver observer)
            => LuvToXYZ(luvColor, ChromaticityMatch.GetStandardWhitePoint(illuminantId, observer));

        /// <summary>Converts Luv to XYZ using an explicit positive, finite reference white.</summary>
        public static CIEXYZ LuvToXYZ(CIELuv luvColor, CIEXYZ whitePoint)
        {
            if (luvColor is null)
                throw new ArgumentNullException(nameof(luvColor));

            ValidateLightness(luvColor.CIEL, nameof(luvColor));
            ValidateFinite(luvColor.CIEu, nameof(luvColor));
            ValidateFinite(luvColor.CIEv, nameof(luvColor));
            ValidateWhitePoint(whitePoint);

            if (luvColor.CIEL == 0.0)
            {
                if (luvColor.CIEu != 0.0 || luvColor.CIEv != 0.0)
                    throw new ArgumentException("L*=0 requires u*=0 and v*=0.", nameof(luvColor));
                return new CIEXYZ();
            }

            double denominator = whitePoint.CIEX + 15.0 * whitePoint.CIEY + 3.0 * whitePoint.CIEZ;
            double referenceU = 4.0 * whitePoint.CIEX / denominator;
            double referenceV = 9.0 * whitePoint.CIEY / denominator;
            double uPrime = luvColor.CIEu / luvColor.CIEL / 13.0 + referenceU;
            double vPrime = luvColor.CIEv / luvColor.CIEL / 13.0 + referenceV;
            if (vPrime <= 0.0)
                throw new ArgumentException("The reconstructed v' chromaticity must be positive.", nameof(luvColor));

            double y = whitePoint.CIEY * RelativeLuminance(luvColor.CIEL);
            return CreateRoundedXyz(
                y * (9.0 * uPrime) / (4.0 * vPrime),
                y,
                y * (12.0 - 3.0 * uPrime - 20.0 * vPrime) / (4.0 * vPrime),
                nameof(luvColor));
        }

        /// <summary>Computes dominant and complementary wavelengths from L*u*v* using the
        /// same integrated reference white for Luv and wavelength calculations.</summary>
        public static ChromaticityWavelengthResult LuvToWavelengths(CIELuv color, StandardObserver observer, Standardilluminant illuminant)
            => LuvToWavelengths(color, observer, GetConversionWhitePoint(illuminant, observer));

        /// <summary>Computes Luv wavelengths using the integrated white of any CIE catalog illuminant.</summary>
        public static ChromaticityWavelengthResult LuvToWavelengths(CIELuv color, StandardObserver observer, string illuminantId)
            => LuvToWavelengths(color, observer, ChromaticityMatch.GetStandardWhitePoint(illuminantId, observer));

        /// <summary>Computes Luv wavelengths relative to its explicit XYZ reference white.</summary>
        /// <remarks>Restores u'v' and xy without intermediate XYZ or coordinate rounding, then uses
        /// xyYToWavelengths. The white must be positive, finite and strictly inside the selected
        /// observer's physical gamut. All inputs must share this observer and reference white;
        /// no chromatic adaptation is performed. Coordinates must be finite and L* nonnegative.
        /// Luv(0,0,0) is black and returns two nulls with IsAchromatic=true; L*=0 with nonzero
        /// u*/v* is invalid. Neutral colors also return two nulls. Results use the same spectral
        /// interpolation and two-decimal nm output as xyYToWavelengths.</remarks>
        public static ChromaticityWavelengthResult LuvToWavelengths(CIELuv color, StandardObserver observer, CIEXYZ whitePoint)
        {
            if (color is null) throw new ArgumentNullException(nameof(color));
            ValidateLightness(color.CIEL, nameof(color));
            ValidateFinite(color.CIEu, nameof(color));
            ValidateFinite(color.CIEv, nameof(color));
            ValidateWhitePoint(whitePoint);

            // Normalize first so large, finite white XYZ values do not overflow their sums.
            double scale = Math.Max(whitePoint.CIEX, Math.Max(whitePoint.CIEY, whitePoint.CIEZ));
            double wx = whitePoint.CIEX / scale, wy = whitePoint.CIEY / scale, wz = whitePoint.CIEZ / scale;
            double sum = wx + wy + wz;
            var white = new CIExyY { CIEx = wx / sum, CIEy = wy / sum, CIEY = 100 };
            if (color.CIEL == 0.0)
            {
                if (color.CIEu != 0.0 || color.CIEv != 0.0)
                    throw new ArgumentException("L*=0 requires u*=0 and v*=0.", nameof(color));
                return xyYToWavelengths(white, observer, white);
            }

            double whiteDenominator = wx + 15.0 * wy + 3.0 * wz;
            double uPrime = color.CIEu / color.CIEL / 13.0 + 4.0 * wx / whiteDenominator;
            double vPrime = color.CIEv / color.CIEL / 13.0 + 9.0 * wy / whiteDenominator;
            ValidateFinite(uPrime, nameof(color));
            ValidateFinite(vPrime, nameof(color));
            double denominator = 6.0 * uPrime - 16.0 * vPrime + 12.0;
            if (vPrime <= 0.0 || denominator <= 0.0)
                throw new ArgumentException("Luv must reconstruct positive v' and a finite physical xy chromaticity.", nameof(color));
            return xyYToWavelengths(new CIExyY
            {
                CIEx = 9.0 * uPrime / denominator,
                CIEy = 4.0 * vPrime / denominator,
                CIEY = 100
            }, observer, white);
        }

        #endregion

        #region From xy to ..
        /// <summary>Computes dominant and complementary wavelengths relative to a custom xy white point.</summary>
        /// <remarks>Uses the selected observer's unrounded 360–830 nm locus and linear interpolation
        /// between its 1 nm samples. Both inputs require finite coordinates and nonnegative Y; Y does not
        /// affect the wavelengths. The sample must lie inside or on the convex physical gamut; the white
        /// must lie strictly inside. Each direction that meets the purple boundary returns null.
        /// Samples within 1e-12 in xy of the white are achromatic and return two nulls.
        /// Results are rounded to two decimals away from zero at midpoints; this is output resolution,
        /// not a claim of 0.01 nm measurement accuracy. All inputs must use the same observer.</remarks>
        public static ChromaticityWavelengthResult xyYToWavelengths(CIExyY color, StandardObserver observer, CIExyY whitePoint)
        {
            if (color is null) throw new ArgumentNullException(nameof(color));
            if (whitePoint is null) throw new ArgumentNullException(nameof(whitePoint));
            var locus = CieSpectralData.GetSpectralLocus(observer);
            var boundary = CieSpectralData.GetChromaticityBoundary(observer);
            ValidateChromaticity(color, nameof(color));
            ValidateChromaticity(whitePoint, nameof(whitePoint));
            double x = color.CIEx, y = color.CIEy, wx = whitePoint.CIEx, wy = whitePoint.CIEy;
            var whiteLocation = LocateChromaticity(wx, wy, boundary);
            if (!whiteLocation.Inside || whiteLocation.Boundary)
                throw new ArgumentOutOfRangeException(nameof(whitePoint), "Reference white must lie strictly inside the spectrum locus and purple boundary.");
            var sampleLocation = LocateChromaticity(x, y, boundary);
            if (!sampleLocation.Inside && !sampleLocation.Boundary)
                throw new ArgumentOutOfRangeException(nameof(color), "Sample chromaticity lies outside the spectrum locus and purple boundary.");
            double dx = x - wx, dy = y - wy;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance <= 1e-12) return new ChromaticityWavelengthResult(null, null, true);
            dx /= distance;
            dy /= distance;
            return new ChromaticityWavelengthResult(
                FindLocusWavelength(wx, wy, dx, dy, locus),
                FindLocusWavelength(wx, wy, -dx, -dy, locus));
        }

        /// <summary>Computes wavelengths using the library's integrated CIE white point for a standard illuminant
        /// and observer. Converts white XYZ to xy without intermediate rounding.</summary>
        public static ChromaticityWavelengthResult xyYToWavelengths(CIExyY color, StandardObserver observer, Standardilluminant illuminant)
        {
            var white = GetConversionWhitePoint(illuminant, observer);
            double sum = white.CIEX + white.CIEY + white.CIEZ;
            return xyYToWavelengths(color, observer, new CIExyY
            {
                CIEx = white.CIEX / sum, CIEy = white.CIEY / sum, CIEY = white.CIEY
            });
        }

        /// <summary>Computes wavelengths relative to the integrated white of any CIE catalog illuminant.</summary>
        public static ChromaticityWavelengthResult xyYToWavelengths(CIExyY color, StandardObserver observer, string illuminantId)
        {
            var white = ChromaticityMatch.GetStandardWhitePoint(illuminantId, observer);
            double sum = white.CIEX + white.CIEY + white.CIEZ;
            return xyYToWavelengths(color, observer, new CIExyY
            {
                CIEx = white.CIEX / sum, CIEy = white.CIEY / sum, CIEY = white.CIEY
            });
        }

        private static void ValidateChromaticity(CIExyY color, string parameter)
        {
            ValidateFinite(color.CIEx, parameter);
            ValidateFinite(color.CIEy, parameter);
            ValidateFinite(color.CIEY, parameter);
            if (color.CIEx < 0 || color.CIEy < 0 || color.CIEx + color.CIEy > 1 + 1e-10 || color.CIEY < 0)
                throw new ArgumentOutOfRangeException(parameter, "Chromaticity requires x >= 0, y >= 0, x + y <= 1 and Y >= 0.");
        }

        private static (bool Inside, bool Boundary) LocateChromaticity(double x, double y, IReadOnlyList<CieChromaticityPoint> locus)
        {
            bool inside = false;
            for (int i = 0; i < locus.Count; i++)
            {
                var a = locus[i];
                var b = locus[(i + 1) % locus.Count];
                double ex = b.X - a.X, ey = b.Y - a.Y;
                double length = Math.Sqrt(ex * ex + ey * ey);
                if (length > 0 && Math.Abs(Cross(x - a.X, y - a.Y, ex, ey)) <= 1e-10 * length &&
                    x >= Math.Min(a.X, b.X) - 1e-10 && x <= Math.Max(a.X, b.X) + 1e-10 &&
                    y >= Math.Min(a.Y, b.Y) - 1e-10 && y <= Math.Max(a.Y, b.Y) + 1e-10)
                    return (true, true);
                if ((a.Y > y) != (b.Y > y) && x < a.X + (y - a.Y) * ex / ey)
                    inside = !inside;
            }
            return (inside, false);
        }

        private static double Cross(double ax, double ay, double bx, double by) => ax * by - ay * bx;

        private static double? FindLocusWavelength(double wx, double wy, double dx, double dy, IReadOnlyList<CieChromaticityPoint> locus)
        {
            double nearest = double.PositiveInfinity;
            double? wavelength = null;
            // Search spectral segments only. In the 10-degree data the red tail retraces
            // earlier red chromaticities; closing at 830 nm would cut off valid reds.
            for (int i = 0; i < locus.Count - 1; i++)
            {
                var a = locus[i];
                var b = locus[(i + 1) % locus.Count];
                double ex = b.X - a.X, ey = b.Y - a.Y;
                double denominator = Cross(dx, dy, ex, ey);
                if (Math.Abs(denominator) <= 1e-14 * Math.Sqrt(ex * ex + ey * ey)) continue;
                double ox = a.X - wx, oy = a.Y - wy;
                double t = Cross(ox, oy, ex, ey) / denominator;
                double u = Cross(ox, oy, dx, dy) / denominator;
                if (t <= 0 || u < -1e-9 || u > 1 + 1e-9 || t >= nearest - 1e-10) continue;
                nearest = t;
                // Repeated/indistinguishable red chromaticities keep the first (shortest)
                // wavelength encountered. xy alone cannot resolve their spectral origin.
                wavelength = a.Wavelength + Math.Max(0, Math.Min(1, u)) * (b.Wavelength - a.Wavelength);
            }
            return wavelength.HasValue ? Math.Round(wavelength.Value, 2, MidpointRounding.AwayFromZero) : (double?)null;
        }

        /// <summary>
        /// Approximates correlated color temperature with the McCamy xy polynomial.
        /// Preserved for compatibility; use xyToLuv1960/luv1960ToCCT for a 1960 UCS search.
        /// </summary>
        /// <param name="xyy">CIE 1931 chromaticity. The luminance Y is ignored.</param>
        /// <returns>Approximate correlated color temperature in kelvin.</returns>
        public static double xyToCCT(CIExyY xyy)
        {
            double n = (xyy.CIEx - 0.3320) / (xyy.CIEy - 0.1858);

            double cct =
                -449 * Math.Pow(n, 3)
                + 3525 * Math.Pow(n, 2)
                - 6823.3 * n
                + 5520.33;

            return NumericPrecision.Round(cct);
        }

        /// <summary>
        /// Converts CIE xyY to XYZ using the supplied luminance.
        /// </summary>
        /// <param name="xyY">Chromaticity and luminance. The y coordinate must be nonzero.</param>
        /// <returns>XYZ rounded to four decimals.</returns>
        public static CIEXYZ xyToXYZ(CIExyY xyY)
        {
            return new CIEXYZ()
            {
                CIEX = NumericPrecision.Round(xyY.CIEx * xyY.CIEY / xyY.CIEy),
                CIEY = NumericPrecision.Round(xyY.CIEY),
                CIEZ = NumericPrecision.Round((1 - xyY.CIEx - xyY.CIEy) * xyY.CIEY / xyY.CIEy)
            };
        }

        /// <summary>
        /// Converts CIE 1931 xy to CIE 1976 u′v′ chromaticity.
        /// </summary>
        /// <param name="xyY">CIE 1931 chromaticity. The luminance Y is ignored.</param>
        /// <returns>u′v′ rounded to four decimals, or (−1, −1) when the denominator is zero.</returns>
        public static CIEuv xyTouv(CIExyY xyY)
        {
            double denom = -2D * xyY.CIEx + 12D * xyY.CIEy + 3D;
            if (denom != 0.0D)
            {
                return new CIEuv
                {
                    CIEu = NumericPrecision.Round((4D * xyY.CIEx) / denom),
                    CIEv = NumericPrecision.Round((9D * xyY.CIEy) / denom),
                };
            }
            return new CIEuv { CIEu = -1, CIEv = -1 };
        }

        #endregion

        private static double LabFunction(double value)
        {
            return value > CieEpsilon
                ? Math.Pow(value, 1.0 / 3.0)
                : (CieKappa * value + 16.0) / 116.0;
        }

        private static double InverseLabFunction(double value)
        {
            return value > 6.0 / 29.0
                ? value * value * value
                : (116.0 * value - 16.0) / CieKappa;
        }

        private static double RelativeLuminance(double lightness)
        {
            return lightness > 8.0
                ? Math.Pow((lightness + 16.0) / 116.0, 3.0)
                : lightness / CieKappa;
        }

        private static void ValidateFinite(double value, string paramName)
        {
            // double.IsFinite is not available on netstandard2.0.
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(paramName, "Color coordinates must be finite.");
        }

        private static void ValidateLightness(double lightness, string paramName)
        {
            ValidateFinite(lightness, paramName);
            if (lightness < 0.0)
                throw new ArgumentOutOfRangeException(paramName, "Lightness must be greater than or equal to zero.");
        }

        private static void ValidateXyzInput(CIEXYZ xyz, string parameter)
        {
            if (xyz is null) throw new ArgumentNullException(parameter);
            ValidateFinite(xyz.CIEX, parameter); ValidateFinite(xyz.CIEY, parameter); ValidateFinite(xyz.CIEZ, parameter);
        }

        private static CIEXYZ ValidateWhitePoint(CIEXYZ whitePoint)
        {
            ValidateXyzInput(whitePoint, nameof(whitePoint));
            if (whitePoint.CIEX <= 0 || whitePoint.CIEY <= 0 || whitePoint.CIEZ <= 0)
                throw new ArgumentOutOfRangeException(nameof(whitePoint), "Reference white XYZ must be positive.");
            return whitePoint;
        }

        private static CIEXYZ GetConversionWhitePoint(Standardilluminant illuminant, StandardObserver observer)
        {
            if (!Enum.IsDefined(typeof(Standardilluminant), illuminant))
                throw new ArgumentOutOfRangeException(nameof(illuminant), illuminant, "Unknown standard illuminant.");
            if (!Enum.IsDefined(typeof(StandardObserver), observer))
                throw new ArgumentOutOfRangeException(nameof(observer), observer, "Unknown standard observer.");
            return ChromaticityMatch.GetStandardWhitePoint(illuminant, observer);
        }

        private static CIEXYZ CreateRoundedXyz(double x, double y, double z, string paramName)
        {
            if (double.IsNaN(x) || double.IsInfinity(x) ||
                double.IsNaN(y) || double.IsInfinity(y) ||
                double.IsNaN(z) || double.IsInfinity(z))
                throw new ArgumentException("Color coordinates cannot be converted to finite XYZ values.", paramName);

            return new CIEXYZ
            {
                CIEX = NumericPrecision.Round(x),
                CIEY = NumericPrecision.Round(y),
                CIEZ = NumericPrecision.Round(z)
            };
        }
    }
}
