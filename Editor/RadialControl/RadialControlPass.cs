#if MA_VRCSDK3_AVATARS

using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEditor.Animations;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using UnityEngine;
using Object = UnityEngine.Object;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Lowers MA Radial Control components onto the avatar's animator: one generated animation clip per
    ///     spoke, a 1D blend tree driven by the dial parameter (mounted on MA's shared blend-tree layer), the
    ///     animator parameter, and the VRChat expression parameter. The menu control itself is contributed by
    ///     the component's MenuSource Visit() during menu assembly.
    /// </summary>
    [RunsOnPlatforms(WellKnownPlatforms.VRChatAvatar30)]
    internal class RadialControlPass : Pass<RadialControlPass>
    {
        internal AnimatorServicesContext _asc;

        protected override void Execute(ndmf.BuildContext context)
        {
            _asc = context.Extension<AnimatorServicesContext>();

            foreach (var component in
                     context.AvatarRootObject.GetComponentsInChildren<ModularAvatarRadialControl>(true))
            {
                ErrorReport.WithContextObject(component, () => ProcessComponent(context, component));
            }
        }

        private void ProcessComponent(ndmf.BuildContext context, ModularAvatarRadialControl component)
        {
            var placements = RadialSpokeLayout.Arrange(component.Spokes, component.AutomaticSpacing,
                component.WrapAround);

            if (placements.Count == 0)
            {
                ErrorReport.ReportError(Localization.L, ErrorSeverity.NonFatal, "error.radial_control.no_spokes");
                return;
            }

            if (!_asc.ControllerContext.Controllers.TryGetValue(VRCAvatarDescriptor.AnimLayerType.FX, out var fx)
                || fx == null)
            {
                return;
            }

            DeclareAnimatorParameter(fx, component);
            DeclareExpressionParameter(context, component);

            BlendTreeRoot.AddBlendTree(context, _asc, BuildTree(component, placements));

            if (component.AddMenuItem && component.GetComponentInParent<ModularAvatarMenuInstaller>() == null)
            {
                ErrorReport.ReportError(Localization.L, ErrorSeverity.Information,
                    "error.radial_control.no_menu_installer");
            }
        }

        private VirtualBlendTree BuildTree(ModularAvatarRadialControl component, List<RadialSpokeLayout.Placement> placements)
        {
            var tree = VirtualBlendTree.Create("Radial " + component.name);
            tree.BlendType = BlendTreeType.Simple1D;
            tree.BlendParameter = component.ParameterName;
            tree.MinThreshold = 0f;
            tree.MaxThreshold = 1f;
            tree.UseAutomaticThresholds = false;

            foreach (var placement in placements)
            {
                var clip = VirtualClip.Create(TreeClipName(component, placement));

                foreach (var binding in placement.Spoke.Bindings)
                {
                    if (RadialCurveBuilder.TryEmitBinding(binding, component, _asc, clip,
                            out var errorKey, out var errorArgs))
                    {
                        continue;
                    }

                    ErrorReport.ReportError(Localization.L, ErrorSeverity.NonFatal, errorKey, errorArgs);
                }

                tree.Children = tree.Children.Add(new VirtualBlendTree.VirtualChildMotion
                {
                    Motion = clip,
                    Threshold = placement.Threshold,
                    CycleOffset = 1,
                    TimeScale = 1
                });
            }

            return tree;
        }

        private static string TreeClipName(ModularAvatarRadialControl component,
            RadialSpokeLayout.Placement placement)
        {
            var label = string.IsNullOrEmpty(placement.Spoke.Label)
                ? placement.Threshold.ToString("0.###")
                : placement.Spoke.Label;

            return "Radial " + component.name + " " + label;
        }

        private void DeclareAnimatorParameter(VirtualAnimatorController fx, ModularAvatarRadialControl component)
        {
            var name = component.ParameterName;

            if (fx.Parameters.TryGetValue(name, out var existing))
            {
                if (existing.type != AnimatorControllerParameterType.Float)
                {
                    ErrorReport.ReportError(Localization.L, ErrorSeverity.NonFatal,
                        "error.radial_control.parameter_type_conflict", name, existing.type);
                }

                return;
            }

            fx.Parameters = fx.Parameters.SetItem(name, new AnimatorControllerParameter
            {
                name = name,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 0f
            });
        }

        /// <summary>
        ///     Registers the dial parameter in the avatar's expression parameters. VRChat's menu fixups blank out
        ///     any menu control naming a parameter which is not declared here, so this has to happen during the
        ///     build rather than being left to the user.
        /// </summary>
        private void DeclareExpressionParameter(ndmf.BuildContext context, ModularAvatarRadialControl component)
        {
            var descriptor = context.AvatarDescriptor;
            if (descriptor == null) return;

            var name = component.ParameterName;
            var expressionParameters = descriptor.expressionParameters;
            if (expressionParameters == null)
            {
                ErrorReport.ReportError(Localization.L, ErrorSeverity.Error,
                    "error.radial_control.no_expression_parameters");
                return;
            }

            if (expressionParameters.parameters != null &&
                expressionParameters.parameters.Any(p => p.name == name))
            {
                return;
            }

            if (!context.IsTemporaryAsset(expressionParameters))
            {
                expressionParameters = Object.Instantiate(expressionParameters);
                descriptor.expressionParameters = expressionParameters;
            }

            var parameters = expressionParameters.parameters
                             ?? new VRCExpressionParameters.Parameter[0];

            expressionParameters.parameters = parameters.Concat(new[]
            {
                new VRCExpressionParameters.Parameter
                {
                    name = name,
                    valueType = VRCExpressionParameters.ValueType.Float,
                    defaultValue = 0f,
                    saved = true,
                    networkSynced = true
                }
            }).ToArray();
        }
    }
}

#endif
