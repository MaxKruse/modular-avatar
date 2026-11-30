#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using nadena.dev.modular_avatar.core.menu;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace nadena.dev.modular_avatar.core
{
    /// <summary>
    ///     Turns a VRChat expression-menu radial puppet dial into a keyframed blend of scene values, without the
    ///     user authoring any animations, blend trees or animator controllers.
    ///     <para>
    ///         The dial drives a single float parameter (VRChat radial puppets always produce 0.0-1.0). Each spoke
    ///         declares the values its bindings should have at that point on the dial, and Modular Avatar generates
    ///         the animation clips, blend tree, animator parameter and menu control at build time.
    ///     </para>
    /// </summary>
    [AddComponentMenu("Modular Avatar/MA Radial Control")]
    [HelpURL("https://modular-avatar.nadena.dev/docs/reference/radial-control?lang=auto")]
    public sealed class ModularAvatarRadialControl : MenuSourceComponent
    {
        /// <summary>
        ///     Prefix used when no parameter name is given.
        /// </summary>
        internal const string AUTO_PARAM_PREFIX = "__MA/Radial/";

        [SerializeField] private string parameter = "";
        [SerializeField] private bool addMenuItem = true;
        [SerializeField] private string menuLabel = "";
        [SerializeField] private Texture2D menuIcon;
        [SerializeField] private bool wrapAround = true;
        [SerializeField] private bool automaticSpacing = true;
        [SerializeField] private List<RadialSpoke> spokes = new List<RadialSpoke>();

        /// <summary>
        ///     The float parameter driven by the dial. Auto-named from the game object when left empty.
        /// </summary>
        public string Parameter
        {
            get => parameter;
            set => parameter = value;
        }

        public string ParameterName =>
            string.IsNullOrWhiteSpace(parameter) ? AUTO_PARAM_PREFIX + gameObject.name : parameter;

        /// <summary>
        ///     When true, a RadialPuppet menu control for this dial is contributed to the menu this component
        ///     is nested under. When false, only the animator machinery is generated, and the parameter can be
        ///     driven by any other control.
        /// </summary>
        public bool AddMenuItem
        {
            get => addMenuItem;
            set => addMenuItem = value;
        }

        public string MenuLabel
        {
            get => menuLabel;
            set => menuLabel = value;
        }

        internal string MenuName => string.IsNullOrEmpty(menuLabel) ? gameObject.name : menuLabel;

        public Texture2D MenuIcon
        {
            get => menuIcon;
            set => menuIcon = value;
        }

        /// <summary>
        ///     When true, the last spoke blends back into the first one, so the dial has no seam.
        /// </summary>
        public bool WrapAround
        {
            get => wrapAround;
            set => wrapAround = value;
        }

        /// <summary>
        ///     When true, spokes are spread evenly around the dial in list order, and RadialSpoke.Angle is ignored.
        /// </summary>
        public bool AutomaticSpacing
        {
            get => automaticSpacing;
            set => automaticSpacing = value;
        }

        public List<RadialSpoke> Spokes => spokes;

        public override void Visit(NodeContext context)
        {
            if (!addMenuItem || spokes == null || spokes.Count == 0) return;

            var control = new VRCExpressionsMenu.Control
            {
                name = MenuName,
                type = VRCExpressionsMenu.Control.ControlType.RadialPuppet,
                icon = menuIcon,
                // VRChat reads the dial value out of the first sub-parameter; the optional `parameter` field
                // (which reports that the puppet is open) is deliberately left unused.
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
                subParameters = new[]
                {
                    new VRCExpressionsMenu.Control.Parameter { name = ParameterName }
                },
                labels = Array.Empty<VRCExpressionsMenu.Control.Label>(),
                subMenu = null,
                value = 0
            };

            context.PushControl(control);
        }
    }
}

#endif
