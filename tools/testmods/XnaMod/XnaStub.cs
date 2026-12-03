// A stand-in for XNA 4.0's Microsoft.Xna.Framework (test only; never shipped): just what XnaMod uses, with the names and
// layout FNA has, so XnaMod compiles against an assembly of that name as a mod for the stock game does. Microsoft's
// own assembly is never used. Delay-signed with XNA 4.0's public key (build.sh), so XnaMod's reference carries XNA's
// identity (4.0.0.0, token 842cf8be1de50553) exactly as a mod built against the real XNA does.
using System.Reflection;
[assembly: AssemblyVersion("4.0.0.0")]
namespace Microsoft.Xna.Framework
{
    public struct Vector2
    {
        public float X, Y;
        public Vector2(float x, float y) { X = x; Y = y; }
    }
}
