#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using nadena.dev.modular_avatar.core;
using nadena.dev.ndmf.animator;
using UnityEditor;
using UnityEngine;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Maps a RadialBinding (scene-level declaration) onto the Unity curve binding it animates, and back:
    ///     EmitBinding* writes the constant curve for one spoke, TryCaptureValue reads the value the target
    ///     currently has so the inspector can offer "capture current values".
    /// </summary>
    internal static class RadialCurveBuilder
    {
        internal const string BlendshapePrefix = "blendShape.";
        internal const string MaterialPrefix = "material.";

        private static readonly string[] ColorChannels = { "r", "g", "b", "a" };

        /// <summary>
        ///     Writes the curve for binding into clip. Returns false when the binding cannot be resolved; the
        ///     caller reports errorKey/errorArgs against the contributing component.
        /// </summary>
        internal static bool TryEmitBinding(
            RadialBinding binding,
            Component contextObject,
            AnimatorServicesContext asc,
            VirtualClip clip,
            out string errorKey,
            out object[] errorArgs
        )
        {
            errorKey = null;
            errorArgs = null;

            if (!TryResolveTarget(binding, contextObject, out var targetObject, out var renderer,
                    out errorKey, out errorArgs))
            {
                return false;
            }

            var path = asc.ObjectPathRemapper.GetVirtualPathForObject(targetObject);

            switch (binding.Kind)
            {
                case RadialBindKind.LocalPosition:
                case RadialBindKind.LocalEulerAngles:
                case RadialBindKind.LocalScale:
                    return TryEmitTransform(binding, path, clip, out errorKey, out errorArgs);
                case RadialBindKind.BlendshapeWeight:
                {
                    var smr = (SkinnedMeshRenderer)renderer;
                    if (IndexOfBlendshape(smr, binding.Channel) < 0)
                    {
                        errorKey = "error.radial_control.unknown_blendshape";
                        errorArgs = new object[] { renderer.name, binding.Channel ?? "" };
                        return false;
                    }
                    return TryEmitBlendshape(binding, path, smr, clip);
                }
                case RadialBindKind.ShaderFloat:
                case RadialBindKind.ShaderColor:
                    return TryEmitShaderProperty(binding, path, renderer, clip, out errorKey, out errorArgs);
                case RadialBindKind.ComponentFloat:
                    return TryEmitComponentProperty(binding, path, targetObject, clip, out errorKey, out errorArgs);
                default:
                    errorKey = "error.radial_control.bad_channel";
                    errorArgs = new object[] { binding.Channel, binding.Kind };
                    return false;
            }
        }

        private static bool TryResolveTarget(
            RadialBinding binding,
            Component contextObject,
            out GameObject targetObject,
            out Renderer renderer,
            out string errorKey,
            out object[] errorArgs
        )
        {
            targetObject = null;
            renderer = null;

            var go = binding.Target != null ? binding.Target.Get(contextObject) : null;
            if (go == null)
            {
                errorKey = "error.radial_control.no_target";
                errorArgs = new object[] { Describe(binding) };
                return false;
            }

            switch (binding.Kind)
            {
                case RadialBindKind.BlendshapeWeight:
                    if (!go.TryGetComponent<SkinnedMeshRenderer>(out var smr))
                    {
                        errorKey = "error.radial_control.bad_target_blendshape";
                        errorArgs = new object[] { go.name };
                        return false;
                    }
                    renderer = smr;
                    break;

                case RadialBindKind.ShaderFloat:
                case RadialBindKind.ShaderColor:
                    renderer = go.GetComponent<Renderer>();
                    if (renderer == null)
                    {
                        errorKey = "error.radial_control.bad_target_renderer";
                        errorArgs = new object[] { go.name };
                        return false;
                    }
                    break;
            }

            targetObject = go;
            errorKey = null;
            errorArgs = null;
            return true;
        }

        private static bool TryEmitTransform(
            RadialBinding binding, string path, VirtualClip clip,
            out string errorKey, out object[] errorArgs
        )
        {
            var axis = binding.Channel != null ? binding.Channel.Trim().ToLowerInvariant() : "";
            if (axis.Length != 1 || axis[0] < 'x' || axis[0] > 'z')
            {
                errorKey = "error.radial_control.bad_axis";
                errorArgs = new object[] { binding.Channel ?? "" };
                return false;
            }

            string prefix;
            switch (binding.Kind)
            {
                case RadialBindKind.LocalPosition: prefix = "m_LocalPosition."; break;
                case RadialBindKind.LocalScale: prefix = "m_LocalScale."; break;
                // Rotation curves use the raw euler representation, matching what the Animation window records.
                default: prefix = "localEulerAnglesRaw."; break;
            }

            clip.SetFloatCurve(
                EditorCurveBinding.FloatCurve(path, typeof(Transform), prefix + axis[0]),
                AnimationCurve.Constant(0, 1, binding.Value)
            );

            errorKey = null;
            errorArgs = null;
            return true;
        }

        private static bool TryEmitBlendshape(
            RadialBinding binding, string path, SkinnedMeshRenderer smr, VirtualClip clip
        )
        {
            clip.SetFloatCurve(
                EditorCurveBinding.FloatCurve(path, typeof(SkinnedMeshRenderer),
                    BlendshapePrefix + binding.Channel),
                AnimationCurve.Constant(0, 1, binding.Value)
            );
            return true;
        }

        private static bool TryEmitShaderProperty(
            RadialBinding binding, string path, Renderer renderer, VirtualClip clip,
            out string errorKey, out object[] errorArgs
        )
        {
            var materials = renderer.sharedMaterials;
            var slot = binding.MaterialSlot;
            if (materials == null || slot < 0 || slot >= materials.Length || materials[slot] == null)
            {
                errorKey = "error.radial_control.no_material_slot";
                errorArgs = new object[] { renderer.name, slot };
                return false;
            }

            var property = binding.Channel ?? "";
            var shaderProperty = property;
            // ShaderColor bindings store "<property>.<r|g|b|a>" in the channel field.
            var dot = property.LastIndexOf('.');
            if (dot > 0) shaderProperty = property.Substring(0, dot);

            if (!materials[slot].HasProperty(shaderProperty))
            {
                errorKey = "error.radial_control.unknown_shader_property";
                errorArgs = new object[] { renderer.name, slot, materials[slot].name, shaderProperty };
                return false;
            }

            // Unity addresses material properties as `material.<name>` on the renderer's own component type;
            // material slots past the first are addressed with a `[n]` prefix.
            var attribute = (slot > 0 ? "[" + slot + "]" + MaterialPrefix : MaterialPrefix) + property;

            clip.SetFloatCurve(
                EditorCurveBinding.FloatCurve(path, renderer.GetType(), attribute),
                AnimationCurve.Constant(0, 1, binding.Value)
            );

            errorKey = null;
            errorArgs = null;
            return true;
        }

        private static bool TryEmitComponentProperty(
            RadialBinding binding, string path, GameObject targetObject, VirtualClip clip,
            out string errorKey, out object[] errorArgs
        )
        {
            var component = FindComponentWithProperty(targetObject, binding.Channel);
            if (component == null)
            {
                errorKey = "error.radial_control.unknown_component_property";
                errorArgs = new object[] { targetObject.name, binding.Channel ?? "" };
                return false;
            }

            clip.SetFloatCurve(
                EditorCurveBinding.FloatCurve(path, component.GetType(), binding.Channel),
                AnimationCurve.Constant(0, 1, binding.Value)
            );

            errorKey = null;
            errorArgs = null;
            return true;
        }

        /// <summary>
        ///     Reads the value binding's target currently has, for "capture current values" in the inspector.
        /// </summary>
        internal static bool TryCaptureValue(RadialBinding binding, Component contextObject, out float value)
        {
            value = 0;

            if (!TryResolveTarget(binding, contextObject, out var targetObject, out var renderer,
                    out _, out _))
            {
                return false;
            }

            switch (binding.Kind)
            {
                case RadialBindKind.LocalPosition:
                    value = Axis(targetObject.transform.localPosition, binding.Channel);
                    return true;
                case RadialBindKind.LocalEulerAngles:
                    value = Axis(targetObject.transform.localEulerAngles, binding.Channel);
                    return true;
                case RadialBindKind.LocalScale:
                    value = Axis(targetObject.transform.localScale, binding.Channel);
                    return true;
                case RadialBindKind.BlendshapeWeight:
                    return TryCaptureBlendshape((SkinnedMeshRenderer)renderer, binding.Channel, ref value);
                case RadialBindKind.ShaderFloat:
                    return TryCaptureShaderFloat(renderer, binding, ref value);
                case RadialBindKind.ShaderColor:
                    return TryCaptureShaderColor(renderer, binding, ref value);
                case RadialBindKind.ComponentFloat:
                    return TryCaptureComponentFloat(targetObject, binding.Channel, ref value);
                default:
                    return false;
            }
        }

        private static bool TryCaptureBlendshape(SkinnedMeshRenderer smr, string name, ref float value)
        {
            var index = IndexOfBlendshape(smr, name);
            if (index < 0) return false;

            value = smr.GetBlendShapeWeight(index);
            return true;
        }

        private static bool TryCaptureShaderFloat(Renderer renderer, RadialBinding binding, ref float value)
        {
            var material = MaterialAt(renderer, binding.MaterialSlot);
            if (material == null || !material.HasProperty(binding.Channel)) return false;

            value = material.GetFloat(binding.Channel);
            return true;
        }

        private static bool TryCaptureShaderColor(Renderer renderer, RadialBinding binding, ref float value)
        {
            SplitColorChannel(binding.Channel, out var property, out var channel);
            var material = MaterialAt(renderer, binding.MaterialSlot);
            if (material == null || property == null || !material.HasProperty(property)) return false;

            var color = material.GetColor(property);
            switch (channel)
            {
                case "r": value = color.r; return true;
                case "g": value = color.g; return true;
                case "b": value = color.b; return true;
                case "a": value = color.a; return true;
                default: return false;
            }
        }

        private static bool TryCaptureComponentFloat(GameObject go, string property, ref float value)
        {
            var component = FindComponentWithProperty(go, property);
            if (component == null) return false;

            var so = new SerializedObject(component);
            var prop = so.FindProperty(property);
            if (prop == null) return false;

            switch (prop.propertyType)
            {
                case SerializedPropertyType.Float:
                    value = prop.floatValue;
                    return true;
                case SerializedPropertyType.Integer:
                    value = prop.intValue;
                    return true;
                case SerializedPropertyType.Boolean:
                    value = prop.boolValue ? 1 : 0;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        ///     Shader scalar properties of a material slot, for the inspector's property dropdown.
        /// </summary>
        internal static List<string> ShaderProperties(Renderer renderer, int slot, bool colors)
        {
            var result = new List<string>();
            var material = MaterialAt(renderer, slot);
            if (material == null) return result;

            var shader = material.shader;
            var count = ShaderUtil.GetPropertyCount(shader);
            for (var i = 0; i < count; i++)
            {
                var type = ShaderUtil.GetPropertyType(shader, i);
                var name = ShaderUtil.GetPropertyName(shader, i);
                if (colors)
                {
                    if (type != ShaderUtil.ShaderPropertyType.Color) continue;
                    foreach (var channel in ColorChannels)
                    {
                        result.Add(name + "." + channel);
                    }
                }
                else if (type != ShaderUtil.ShaderPropertyType.Float && type != ShaderUtil.ShaderPropertyType.Range)
                {
                    continue;
                }
                else
                {
                    result.Add(name);
                }
            }

            return result;
        }

        internal static int IndexOfBlendshape(SkinnedMeshRenderer smr, string name)
        {
            if (smr == null || smr.sharedMesh == null || string.IsNullOrEmpty(name)) return -1;

            for (var i = 0; i < smr.sharedMesh.blendShapeCount; i++)
            {
                if (smr.sharedMesh.GetBlendShapeName(i) == name) return i;
            }

            return -1;
        }

        internal static List<string> BlendshapeNames(SkinnedMeshRenderer smr)
        {
            var result = new List<string>();
            if (smr == null || smr.sharedMesh == null) return result;

            for (var i = 0; i < smr.sharedMesh.blendShapeCount; i++)
            {
                result.Add(smr.sharedMesh.GetBlendShapeName(i));
            }

            return result;
        }

        internal static Material MaterialAt(Renderer renderer, int slot)
        {
            if (renderer == null) return null;

            var materials = renderer.sharedMaterials;
            if (materials == null || slot < 0 || slot >= materials.Length) return null;

            return materials[slot];
        }

        internal static void SplitColorChannel(string channel, out string property, out string colorChannel)
        {
            colorChannel = null;
            property = channel;

            if (channel == null) return;

            var dot = channel.LastIndexOf('.');
            if (dot <= 0) return;

            var tail = channel.Substring(dot + 1).ToLowerInvariant();
            foreach (var candidate in ColorChannels)
            {
                if (tail != candidate) continue;

                property = channel.Substring(0, dot);
                colorChannel = tail;
                return;
            }
        }

        /// <summary>
        ///     Finds which component on the target declares a serialized float-ish property of this name; the
        ///     curve binding must name that component's type.
        /// </summary>
        private static Component FindComponentWithProperty(GameObject go, string property)
        {
            if (go == null || string.IsNullOrEmpty(property)) return null;

            foreach (var component in go.GetComponents<Component>())
            {
                if (component == null || component is Transform) continue;

                var so = new SerializedObject(component);
                var prop = so.FindProperty(property);
                if (prop == null) continue;

                if (prop.propertyType == SerializedPropertyType.Float
                    || prop.propertyType == SerializedPropertyType.Integer
                    || prop.propertyType == SerializedPropertyType.Boolean)
                {
                    return component;
                }
            }

            return null;
        }

        private static float Axis(Vector3 v, string channel)
        {
            switch (channel != null ? channel.Trim().ToLowerInvariant() : "")
            {
                case "y": return v.y;
                case "z": return v.z;
                default: return v.x;
            }
        }

        private static string Describe(RadialBinding binding)
        {
            return binding.Kind + " " + (binding.Channel ?? "");
        }
    }
}

#endif
