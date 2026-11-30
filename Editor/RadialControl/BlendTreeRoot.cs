#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Immutable;
using nadena.dev.ndmf;
using nadena.dev.ndmf.animator;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Per-build holder for MA's shared "all generated blend trees share one FX layer" root, so that
    ///     every feature which contributes a blend tree (Merge Blend Tree, Radial Control, ...) costs a
    ///     single animator layer instead of one per component.
    /// </summary>
    internal class BlendTreeRootState
    {
        internal VirtualBlendTree Root;
    }

    internal static class BlendTreeRoot
    {
        internal static void EnsureAlwaysOneParameter(VirtualAnimatorController fx)
        {
            fx.Parameters = fx.Parameters.SetItem(MergeBlendTreePass.ALWAYS_ONE, new AnimatorControllerParameter
            {
                name = MergeBlendTreePass.ALWAYS_ONE,
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1
            });
        }

        /// <summary>
        ///     Returns the Direct blend tree which roots MA's shared blend-tree layer, creating the layer on
        ///     first use within this build.
        /// </summary>
        internal static VirtualBlendTree GetOrCreate(ndmf.BuildContext context, AnimatorServicesContext asc)
        {
            var state = context.GetState<BlendTreeRootState>();
            if (state.Root != null) return state.Root;

            if (!asc.ControllerContext.Controllers.TryGetValue(VRCAvatarDescriptor.AnimLayerType.FX, out var fx)
                || fx == null)
            {
                throw new Exception("FX layer not found");
            }

            var layer = fx.AddLayer(new LayerPriority(int.MinValue), MergeBlendTreePass.BlendTreeLayerName);
            var stateMachine = layer.StateMachine;

            var root = VirtualBlendTree.Create("Root");
            var state2 = stateMachine.AddState("State", root);
            stateMachine.DefaultState = state2;
            state2.WriteDefaultValues = true;

            var layerControl = ScriptableObject.CreateInstance<ModularAvatarMMDLayerControl>();
            layerControl.DisableInMMDMode = false;
            stateMachine.Behaviours = ImmutableList<StateMachineBehaviour>.Empty.Add(layerControl);

            root.BlendType = BlendTreeType.Direct;
            root.BlendParameter = MergeBlendTreePass.ALWAYS_ONE;

            EnsureAlwaysOneParameter(fx);

            state.Root = root;
            return root;
        }

        /// <summary>
        ///     Mounts a blend tree on the shared root at full weight, driven by the always-one parameter.
        /// </summary>
        internal static void AddBlendTree(ndmf.BuildContext context, AnimatorServicesContext asc, VirtualBlendTree tree)
        {
            var root = GetOrCreate(context, asc);

            root.Children = root.Children.Add(new VirtualBlendTree.VirtualChildMotion
            {
                Motion = tree,
                DirectBlendParameter = MergeBlendTreePass.ALWAYS_ONE,
                Threshold = 1,
                CycleOffset = 1,
                TimeScale = 1
            });
        }
    }
}

#endif
