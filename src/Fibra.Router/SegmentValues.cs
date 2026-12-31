using System.Globalization;

namespace Fibra;

/// <summary>
/// Reads parts of an address as other types, in a switch on Address.Segments: ["orders", { AsInt: int id }].
/// </summary>
/// <remarks>
/// The segments stay strings. With a union of string and int, C# would take a segment for one or the other, so that
/// ["orders", int id] never matches after ["orders", "new"].
/// </remarks>
public static class SegmentValues
{
    extension(string segment)
    {
        /// <summary>The whole number that this is, such as "5" or "-5", or null. The user's language makes no difference.</summary>
        public int? AsInt =>
            int.TryParse(segment, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;

        /// <summary>The Guid that this is, in any of the formats of Guid.ToString, or null.</summary>
        public Guid? AsGuid => Guid.TryParse(segment, out var guid) ? guid : null;
    }
}
