using System.Runtime.CompilerServices;

[assembly: IgnoresAccessChecksTo("sts2")]

namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Offline builds reference a publicized sts2.dll. The runtime game still has the original
    /// internal/private visibility, so the CLR needs this attribute to allow those calls at runtime.
    /// The official Krafs.Publicizer build emits the same assembly-level attribute.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    internal sealed class IgnoresAccessChecksToAttribute : Attribute
    {
        public IgnoresAccessChecksToAttribute(string assemblyName) => AssemblyName = assemblyName;

        public string AssemblyName { get; }
    }
}
