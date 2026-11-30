#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using nadena.dev.modular_avatar.core.editor;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using AvatarProcessor = nadena.dev.ndmf.AvatarProcessor;

namespace nadena.dev.modular_avatar.test.Tests
{
    public class RadialControlTests : TestBase
    {
        private const string DialParameter = "TestDial";

        [Test]
        public void AutomaticSpacingWithWrapClosesTheDial()
        {
            var spokes = Spokes(3);

            var placements = RadialSpokeLayout.Arrange(spokes, true, true);

            Assert.AreEqual(4, placements.Count);
            Assert.AreEqual(0f, placements[0].Threshold, 0.0001f);
            Assert.AreEqual(1f / 3f, placements[1].Threshold, 0.0001f);
            Assert.AreEqual(2f / 3f, placements[2].Threshold, 0.0001f);
            Assert.AreEqual(1f, placements[3].Threshold, 0.0001f);
            Assert.AreSame(placements[0].Spoke, placements[3].Spoke);
        }

        [Test]
        public void AutomaticSpacingWithoutWrapEndsAtOne()
        {
            var placements = RadialSpokeLayout.Arrange(Spokes(3), true, false);

            Assert.AreEqual(3, placements.Count);
            Assert.AreEqual(0f, placements[0].Threshold, 0.0001f);
            Assert.AreEqual(0.5f, placements[1].Threshold, 0.0001f);
            Assert.AreEqual(1f, placements[2].Threshold, 0.0001f);
        }

        [Test]
        public void ManualAnglesAreSortedAroundTheDial()
        {
            var spokes = new List<RadialSpoke>();
            spokes.Add(Spoke(270f));
            spokes.Add(Spoke(0f));
            spokes.Add(Spoke(90f));

            var placements = RadialSpokeLayout.Arrange(spokes, false, false);

            Assert.AreEqual(3, placements.Count);
            Assert.AreEqual(0f, placements[0].Threshold, 0.0001f);
            Assert.AreEqual(0.25f, placements[1].Threshold, 0.0001f);
            Assert.AreEqual(0.75f, placements[2].Threshold, 0.0001f);
        }

        [Test]
        public void GeneratesBlendTreeParameterExpressionParameterAndMenuControl()
        {
            var root = BuildAvatar(out var dial, out var bone);

            var spokeLow = AddSpoke(dial, 0f);
            AddBinding(spokeLow, bone, RadialBindKind.LocalPosition, "x", 0.25f);
            var spokeHigh = AddSpoke(dial, 180f);
            AddBinding(spokeHigh, bone, RadialBindKind.LocalPosition, "x", 1.5f);

            AvatarProcessor.ProcessAvatar(root);

            var descriptor = root.GetComponent<VRCAvatarDescriptor>();

            // Animator parameter
            var fxController = FindController(root, VRCAvatarDescriptor.AnimLayerType.FX).animatorController
                as AnimatorController;
            Assert.IsNotNull(fxController);
            Assert.IsTrue(fxController.parameters.Any(p =>
                p.name == DialParameter && p.type == AnimatorControllerParameterType.Float));

            // Blend tree mounted on MA's shared blend-tree layer
            var layer = findFxLayer(root, MergeBlendTreePass.BlendTreeLayerName);
            var shared = layer.stateMachine.states[0].state.motion as BlendTree;
            Assert.IsNotNull(shared);

            var radial = shared.children.Select(c => c.motion).OfType<BlendTree>().SingleOrDefault();
            Assert.IsNotNull(radial, "Expected one radial blend tree on the shared layer");
            Assert.AreEqual(BlendTreeType.Simple1D, radial.blendType);
            Assert.AreEqual(DialParameter, radial.blendParameter);
            Assert.AreEqual(3, radial.children.Length); // 2 spokes + wrap duplicate
            Assert.AreEqual(0f, radial.children[0].threshold, 0.0001f);
            Assert.AreEqual(0.5f, radial.children[1].threshold, 0.0001f);
            Assert.AreEqual(1f, radial.children[2].threshold, 0.0001f);

            // Generated clip curves address the avatar-relative path of the bound object
            var clip = radial.children[1].motion as AnimationClip;
            Assert.IsNotNull(clip);
            var bindings = AnimationUtility.GetCurveBindings(clip)
                .Where(b => b.propertyName == "m_LocalPosition.x" && b.path == "Bone").ToList();
            Assert.AreEqual(1, bindings.Count, "Expected a local position curve for the bound bone");
            var curve = AnimationUtility.GetEditorCurve(clip, bindings[0]);
            Assert.AreEqual(1.5f, curve.keys[0].value, 0.0001f);

            // Expression parameter, so that menu fixups do not blank the control's sub-parameter
            var expressionParameter = descriptor.expressionParameters.parameters
                .FirstOrDefault(p => p.name == DialParameter);
            Assert.IsNotNull(expressionParameter);
            Assert.AreEqual(VRCExpressionParameters.ValueType.Float, expressionParameter.valueType);
            Assert.IsTrue(expressionParameter.saved);
            Assert.IsTrue(expressionParameter.networkSynced);

            // Radial puppet menu control
            var control = FindControl(descriptor.expressionsMenu, "Dial");
            Assert.IsNotNull(control);
            Assert.AreEqual(VRCExpressionsMenu.Control.ControlType.RadialPuppet, control.type);
            Assert.AreEqual(1, control.subParameters.Length);
            Assert.AreEqual(DialParameter, control.subParameters[0].name);
        }

        [Test]
        public void ParameterIsNotDeclaredTwiceWhenAlreadyPresent()
        {
            var root = BuildAvatar(out var dial, out var bone);

            var spokeLow = AddSpoke(dial, 0f);
            AddBinding(spokeLow, bone, RadialBindKind.LocalScale, "y", 2f);
            var spokeHigh = AddSpoke(dial, 180f);
            AddBinding(spokeHigh, bone, RadialBindKind.LocalScale, "y", 3f);

            AvatarProcessor.ProcessAvatar(root);

            var descriptor = root.GetComponent<VRCAvatarDescriptor>();
            Assert.AreEqual(1, descriptor.expressionParameters.parameters.Count(p => p.name == DialParameter));
        }

        private static GameObject BuildAvatar(out ModularAvatarRadialControl dial, out GameObject bone)
        {
            var root = CreateRoot("root");

            bone = CreateChild(root, "Bone");

            // The dial contributes its menu control from wherever it sits inside the menu hierarchy.
            var menuPage = CreateChild(root, "MenuPage");
            menuPage.AddComponent<ModularAvatarMenuInstaller>();

            var dialObject = CreateChild(menuPage, "Dial");
            dial = dialObject.AddComponent<ModularAvatarRadialControl>();
            dial.Parameter = DialParameter;

            var vrcConfig = root.AddComponent<ModularAvatarVRChatSettings>();
            vrcConfig.MMDWorldSupport = false;

            return root;
        }

        private static RadialSpoke AddSpoke(ModularAvatarRadialControl dial, float angle)
        {
            var spoke = Spoke(angle);
            dial.Spokes.Add(spoke);
            return spoke;
        }

        private static RadialSpoke Spoke(float angle)
        {
            return new RadialSpoke
            {
                Angle = angle
            };
        }

        private static List<RadialSpoke> Spokes(int count)
        {
            var spokes = new List<RadialSpoke>();
            for (var i = 0; i < count; i++) spokes.Add(Spoke(i * 360f / count));

            return spokes;
        }

        private static void AddBinding(RadialSpoke spoke, GameObject target, RadialBindKind kind, string channel,
            float value)
        {
            spoke.Bindings.Add(new RadialBinding
            {
                Kind = kind,
                Channel = channel,
                Value = value
            }.WithTarget(target));
        }

        private static VRCExpressionsMenu.Control FindControl(VRCExpressionsMenu menu, string name)
        {
            if (menu == null) return null;

            foreach (var control in menu.controls)
            {
                if (control.name == name) return control;

                var nested = FindControl(control.subMenu, name);
                if (nested != null) return nested;
            }

            return null;
        }
    }

    internal static class RadialTestBindingExtensions
    {
        internal static RadialBinding WithTarget(this RadialBinding binding, GameObject target)
        {
            binding.Target.Set(target);
            return binding;
        }
    }
}

#endif
