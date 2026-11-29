// [Preview]: a part of the API that isn't stable yet. It isn't covered by the API version (it may change or go in any
// Works release), it's left out of api/UnderRailWorks.api.txt, and a mod that uses it gets a note in the Mods tab.
// Parts built for one mod so far (co-op's plumbing, Wall Vision's drawing) stay here until a second user shows what
// shape they should keep. docs/Versioning.md.
using System;

namespace UnderRailWorks
{
    // Marks a part of the API that isn't stable yet (not covered by the API version); Why says what it was built for.
    [AttributeUsage(AttributeTargets.All, Inherited = false)]
    public sealed class PreviewAttribute : Attribute
    {
        // Marks a preview part without saying why.
        public PreviewAttribute() { }
        // Marks a preview part, with what it was built for (e.g. "multiplayer: built for Co-op so far").
        public PreviewAttribute(string why) { Why = why; }
        // What the preview part was built for; null when not given.
        public string Why { get; private set; }
    }
}
