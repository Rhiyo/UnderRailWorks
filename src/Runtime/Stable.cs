// [Stable("0.0.5")]: a part of the API that is promised to stay (docs/Versioning.md). Everything without it is
// experimental: it may be renamed, changed or removed in any release, each such change listed in CHANGELOG.md. A stable
// member is not removed, renamed or changed in meaning without notice: its old form keeps working, marked [Obsolete]
// with the replacement named. The build records the stable members in api/UnderRailWorks.api.txt at each release and
// fails when one is gone or changed (tools/apicheck/ApiSurface.cs). A member is promoted one at a time, by the steps in
// the works-api-change skill; at 0.0.1 nothing is stable.
using System;

namespace UnderRailWorks
{
    // Marks a type or member as stable since a Works release (Since, e.g. "0.0.5"); anything without it is experimental.
    // On a type it covers the type itself (its kind, base type and, for an enum, its values), not its members: each
    // member is promoted on its own.
    [AttributeUsage(AttributeTargets.All, Inherited = false)]
    public sealed class StableAttribute : Attribute
    {
        // Marks it stable since that Works release ("0.0.5").
        public StableAttribute(string since) { Since = since; }
        // The Works release it became stable in ("0.0.5").
        public string Since { get; private set; }
    }
}
