#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using UnityEngine;

namespace nadena.dev.modular_avatar.core
{
    /// <summary>
    ///     What a single radial binding animates. All kinds resolve to a single float curve at build time,
    ///     except ShaderColor which expands to four (r, g, b, a).
    /// </summary>
    public enum RadialBindKind
    {
        LocalPosition = 0,
        LocalEulerAngles = 1,
        LocalScale = 2,
        BlendshapeWeight = 3,
        ShaderFloat = 4,
        ShaderColor = 5,
        ComponentFloat = 6
    }

    /// <summary>
    ///     One animated value, and the value it should have at a given spoke.
    /// </summary>
    [Serializable]
    public class RadialBinding
    {
        [SerializeField] internal RadialBindKind kind = RadialBindKind.LocalPosition;
        [SerializeField] internal AvatarObjectReference target = new AvatarObjectReference();
        [SerializeField] internal int materialSlot;
        [SerializeField] internal string channel = "";
        [SerializeField] internal float value;

        public RadialBindKind Kind
        {
            get => kind;
            set => kind = value;
        }

        public AvatarObjectReference Target => target;

        /// <summary>
        ///     Material slot index, for ShaderFloat and ShaderColor bindings.
        /// </summary>
        public int MaterialSlot
        {
            get => materialSlot;
            set => materialSlot = value;
        }

        /// <summary>
        ///     Meaning depends on Kind: "x"/"y"/"z" for transform bindings, a blendshape name for
        ///     BlendshapeWeight, a shader property name for ShaderFloat/ShaderColor, or a serialized
        ///     property name for ComponentFloat.
        /// </summary>
        public string Channel
        {
            get => channel;
            set => channel = value;
        }

        public float Value
        {
            get => value;
            set => this.value = value;
        }
    }

    /// <summary>
    ///     A keyframe of the radial control, placed at Angle on the dial.
    /// </summary>
    [Serializable]
    public class RadialSpoke
    {
        [SerializeField] internal string label = "";
        [SerializeField] internal float angle;
        [SerializeField] internal List<RadialBinding> bindings = new List<RadialBinding>();

        public string Label
        {
            get => label;
            set => label = value;
        }

        /// <summary>
        ///     Position on the dial in degrees (0-360). Ignored when the component uses automatic spacing.
        /// </summary>
        public float Angle
        {
            get => angle;
            set => angle = value;
        }

        public List<RadialBinding> Bindings => bindings;
    }
}

#endif
