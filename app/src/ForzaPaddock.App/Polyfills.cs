using System;

// The app targets .NET Framework 4.8 (ForzaPaddock.App.csproj). Shapes the compiler needs that the framework does
// not ship live here; drop each one if the app ever moves to .NET 5 or newer (it would collide, CS0436).
namespace System.Diagnostics.CodeAnalysis
{
    /// <summary>
    /// Tells the compiler which fields a method sets (MainForm.BuildUi), so the constructor that calls it needs no
    /// "null!" on them. Newer runtimes ship this attribute; the compiler only needs its shape.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false, AllowMultiple = true)]
    internal sealed class MemberNotNullAttribute : Attribute
    {
        public MemberNotNullAttribute(params string[] members)
        {
            Members = members;
        }

        public string[] Members { get; }
    }
}
