namespace ChromaticityDotNet
{
    /// <summary>Information about the calculation library.</summary>
    public class ChromaticityDotNetCore
    {
        /// <summary>Package version in major.minor.patch format.</summary>
        public static string Version = typeof(ChromaticityDotNetCore).Assembly.GetName().Version!.ToString(3);
    }
}
