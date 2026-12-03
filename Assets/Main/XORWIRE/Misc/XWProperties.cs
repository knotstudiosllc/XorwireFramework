using System;
using UnityEngine;

namespace Xorwire.Properties
{
    [Serializable]
    public struct TagReference : IEquatable<TagReference>
    {
        [SerializeField] private string tag;
    
        public TagReference(string tag) => this.tag = tag;
    
        public static implicit operator string(TagReference reference) => reference.tag;
        public static implicit operator TagReference(string tag) => new(tag);
    
        public readonly override string ToString() => tag;
    
        public readonly bool Equals(TagReference other) => tag == other.tag;
        public readonly override bool Equals(object obj) => obj is TagReference other && Equals(other);
        public readonly override int GetHashCode() => tag != null ? tag.GetHashCode() : 0;
    
        public static bool operator ==(TagReference a, TagReference b) => a.tag == b.tag;
        public static bool operator !=(TagReference a, TagReference b) => !(a == b);
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RendererMaterialAttribute : PropertyAttribute
    {
        public readonly string sourceRendererProperty;

        public RendererMaterialAttribute(string sourceRendererProperty)
        {
            this.sourceRendererProperty = sourceRendererProperty;
        }
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RendererMaterialsAttribute : PropertyAttribute
    {
        public readonly string sourceRendererProperty;

        public RendererMaterialsAttribute(string sourceRendererProperty)
        {
            this.sourceRendererProperty = sourceRendererProperty;
        }
    }
}