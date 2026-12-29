using static ChromaticityDotNet.Model.DataModel;
using static ChromaticityDotNet.Model.StandardChromaticityModel.StandardilluminantClass;

namespace ChromaticityDotNet.Model
{
    /// <summary>Full-precision color and matching white on the reflectance grid.
    /// Mutable coordinate types are returned as independent copies.</summary>
    public sealed class SpectralColor
    {
        private readonly CIEXYZ _xyz, _white;
        private readonly CIELAB _lab;
        private readonly CIELuv _luv;

        /// <summary>Canonical catalog ID, a supplied lamp name, or null for an unnamed SPD.</summary>
        public string? Illuminant { get; }
        public StandardObserver Observer { get; }
        public int StartingWavelength { get; }
        public int EndingWavelength { get; }
        public int WavelengthInterval { get; }
        public CIEXYZ XYZ => Copy(_xyz);
        public CIEXYZ WhitePoint => Copy(_white);
        public CIELAB Lab => new CIELAB(_lab.CIEL, _lab.CIEA, _lab.CIEB);
        public CIELCH Lch { get; }
        public CIELuv Luv => new CIELuv { CIEL = _luv.CIEL, CIEu = _luv.CIEu, CIEv = _luv.CIEv };
        /// <summary>CIE 1931 xyY. Black has no chromaticity.</summary>
        public CIExyY? xyY
        {
            get
            {
                double sum = _xyz.CIEX + _xyz.CIEY + _xyz.CIEZ;
                return sum == 0 ? null : new CIExyY { CIEx = _xyz.CIEX / sum, CIEy = _xyz.CIEY / sum, CIEY = _xyz.CIEY };
            }
        }

        /// <summary>CIE 1976 u′v′. Black has no chromaticity.</summary>
        public CIEuv? UpVp
        {
            get
            {
                double d = _xyz.CIEX + 15 * _xyz.CIEY + 3 * _xyz.CIEZ;
                return d == 0 ? null : new CIEuv { CIEu = 4 * _xyz.CIEX / d, CIEv = 9 * _xyz.CIEY / d };
            }
        }

        internal SpectralColor(Spectrum grid, string? illuminant, StandardObserver observer,
            CIEXYZ xyz, CIEXYZ white, CIELAB lab, CIELCH lch, CIELuv luv)
        {
            StartingWavelength = grid.StartingWavelength;
            EndingWavelength = grid.EndingWavelength;
            WavelengthInterval = grid.WavelengthInterval;
            Illuminant = illuminant;
            Observer = observer;
            _xyz = xyz; _white = white; _lab = lab; Lch = lch; _luv = luv;
        }

        private static CIEXYZ Copy(CIEXYZ xyz) => new CIEXYZ { CIEX = xyz.CIEX, CIEY = xyz.CIEY, CIEZ = xyz.CIEZ };
    }
}
