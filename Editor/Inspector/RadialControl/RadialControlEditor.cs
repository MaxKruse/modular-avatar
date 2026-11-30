#if MA_VRCSDK3_AVATARS

using System.Collections.Generic;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEngine;
using static nadena.dev.modular_avatar.core.editor.Localization;

namespace nadena.dev.modular_avatar.core.editor
{
    [CustomPropertyDrawer(typeof(RadialBindKind))]
    internal class RadialBindKindDrawer : EnumDrawer<RadialBindKind>
    {
        protected override string localizationPrefix => "radial_control.binding.kind";
    }

    [CustomEditor(typeof(ModularAvatarRadialControl))]
    internal class RadialControlEditor : MAEditorBase
    {
        private static readonly string[] Axes = { "x", "y", "z" };

        private readonly List<bool> _foldouts = new List<bool>();

        private string _captureWarning;

        protected override void OnInnerInspectorGUI()
        {
            var serialized = serializedObject;
            serialized.Update();

            var component = (ModularAvatarRadialControl)target;

            EditorGUILayout.LabelField(G("radial_control.help"), EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();

            DrawMenuSettings(serialized);

            var spokes = serialized.FindProperty("spokes");
            SyncFoldouts(spokes.arraySize + 1);

            for (var index = 0; index < spokes.arraySize; index++)
            {
                DrawSpoke(spokes, index, component);

                if (index >= spokes.arraySize) break; // spoke list shrank under us
            }

            if (GUILayout.Button(G("radial_control.spoke.add")))
            {
                AddSpoke(spokes);
            }

            if (!string.IsNullOrEmpty(_captureWarning))
            {
                EditorGUILayout.HelpBox(_captureWarning, MessageType.Info);
            }

            serialized.ApplyModifiedProperties();
        }

        private static void DrawMenuSettings(SerializedObject serialized)
        {
            EditorGUILayout.PropertyField(serialized.FindProperty("parameter"), G("radial_control.parameter"));

            var addMenuItem = serialized.FindProperty("addMenuItem");
            EditorGUILayout.PropertyField(addMenuItem, G("radial_control.add_menu_item"));

            if (addMenuItem.boolValue)
            {
                using (new EditorGUI.IndentLevelScope())
                {
                    EditorGUILayout.PropertyField(serialized.FindProperty("menuLabel"),
                        G("radial_control.menu_label"));
                    EditorGUILayout.PropertyField(serialized.FindProperty("menuIcon"), G("radial_control.menu_icon"));
                }
            }

            EditorGUILayout.PropertyField(serialized.FindProperty("automaticSpacing"),
                G("radial_control.automatic_spacing"));
            EditorGUILayout.PropertyField(serialized.FindProperty("wrapAround"), G("radial_control.wrap_around"));
            EditorGUILayout.Space();
        }

        private void DrawSpoke(SerializedProperty spokes, int index, ModularAvatarRadialControl component)
        {
            var spoke = spokes.GetArrayElementAtIndex(index);
            var label = spoke.FindPropertyRelative("label");
            var bindings = spoke.FindPropertyRelative("bindings");

            var text = string.IsNullOrEmpty(label.stringValue)
                ? string.Format(G("radial_control.spoke").text, index + 1)
                : label.stringValue;

            _foldouts[index] = EditorGUILayout.Foldout(_foldouts[index], text, true);
            if (!_foldouts[index]) return;

            using (new EditorGUI.IndentLevelScope())
            {
                EditorGUILayout.PropertyField(label, G("radial_control.spoke.label"));

                if (!serializedObject.FindProperty("automaticSpacing").boolValue)
                {
                    EditorGUILayout.PropertyField(spoke.FindPropertyRelative("angle"),
                        G("radial_control.spoke.angle"));
                }

                for (var i = 0; i < bindings.arraySize; i++)
                {
                    DrawBinding(bindings.GetArrayElementAtIndex(i), component, index, i);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(G("radial_control.binding.add")))
                    {
                        AddBinding(bindings);
                    }

                    if (GUILayout.Button(G("radial_control.binding.capture"), GUILayout.Width(160)))
                    {
                        CaptureSpoke(component, index);
                    }

                    if (GUILayout.Button(G("radial_control.spoke.remove"), GUILayout.Width(110)))
                    {
                        spokes.DeleteArrayElementAtIndex(index);
                        _foldouts.RemoveAt(index);
                    }
                }
            }
        }

        private static void DrawBinding(SerializedProperty binding, ModularAvatarRadialControl component,
            int spokeIndex, int bindingIndex)
        {
            var kind = (RadialBindKind)binding.FindPropertyRelative("kind").enumValueIndex;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(binding.FindPropertyRelative("kind"),
                    G("radial_control.binding.kind"));
                EditorGUILayout.PropertyField(binding.FindPropertyRelative("target"),
                    G("radial_control.binding.target"));
            }

            if (kind == RadialBindKind.ShaderFloat || kind == RadialBindKind.ShaderColor)
            {
                EditorGUILayout.PropertyField(binding.FindPropertyRelative("materialSlot"),
                    G("radial_control.binding.material_slot"));
            }

            var channel = binding.FindPropertyRelative("channel");
            var live = LiveBinding(component, spokeIndex, bindingIndex);

            if (live != null && TryGetChannelOptions(live, component, out var options))
            {
                DrawChannelDropdown(channel, options);
            }
            else
            {
                EditorGUILayout.PropertyField(channel, G("radial_control.binding.channel"));
            }

            EditorGUILayout.PropertyField(binding.FindPropertyRelative("value"), G("radial_control.binding.value"));
        }

        private static void DrawChannelDropdown(SerializedProperty channel, List<string> options)
        {
            var selected = EditorGUILayout.Popup(G("radial_control.binding.channel").text,
                Mathf.Max(options.IndexOf(channel.stringValue), 0), options.ToArray());

            if (selected < 0 || selected >= options.Count) return;

            if (options[selected] != channel.stringValue)
            {
                channel.stringValue = options[selected];
            }
        }

        /// <summary>
        ///     Offers a dropdown of valid channels when the binding's target is set up well enough to inspect.
        /// </summary>
        private static bool TryGetChannelOptions(RadialBinding binding, Component contextObject,
            out List<string> options)
        {
            options = null;

            switch (binding.Kind)
            {
                case RadialBindKind.LocalPosition:
                case RadialBindKind.LocalEulerAngles:
                case RadialBindKind.LocalScale:
                    options = new List<string>(Axes);
                    return true;
            }

            var go = binding.Target != null ? binding.Target.Get(contextObject) : null;
            if (go == null) return false;

            switch (binding.Kind)
            {
                case RadialBindKind.BlendshapeWeight:
                    if (!go.TryGetComponent<SkinnedMeshRenderer>(out var smr)) return false;
                    options = RadialCurveBuilder.BlendshapeNames(smr);
                    return options.Count > 0;

                case RadialBindKind.ShaderFloat:
                case RadialBindKind.ShaderColor:
                    var renderer = go.GetComponent<Renderer>();
                    if (renderer == null) return false;
                    options = RadialCurveBuilder.ShaderProperties(renderer, binding.MaterialSlot,
                        binding.Kind == RadialBindKind.ShaderColor);
                    return options.Count > 0;

                default:
                    return false;
            }
        }

        private void CaptureSpoke(ModularAvatarRadialControl component, int spokeIndex)
        {
            serializedObject.ApplyModifiedProperties();

            var spoke = component.Spokes[spokeIndex];
            var captured = 0;

            foreach (var binding in spoke.Bindings)
            {
                if (!RadialCurveBuilder.TryCaptureValue(binding, component, out var value)) continue;

                binding.Value = value;
                captured++;
            }

            EditorUtility.SetDirty(component);

            _captureWarning = captured == spoke.Bindings.Count
                ? null
                : string.Format(G("radial_control.binding.capture_partial").text, captured, spoke.Bindings.Count);
        }

        private static RadialBinding LiveBinding(ModularAvatarRadialControl component, int spokeIndex,
            int bindingIndex)
        {
            if (component.Spokes == null || spokeIndex >= component.Spokes.Count) return null;

            var bindings = component.Spokes[spokeIndex].Bindings;
            return bindings != null && bindingIndex < bindings.Count ? bindings[bindingIndex] : null;
        }

        private static void AddSpoke(SerializedProperty spokes)
        {
            var index = spokes.arraySize;
            spokes.InsertArrayElementAtIndex(index);

            var spoke = spokes.GetArrayElementAtIndex(index);
            spoke.FindPropertyRelative("label").stringValue = "Spoke " + (index + 1);
            spoke.FindPropertyRelative("angle").floatValue = index * 90f;

            var bindings = spoke.FindPropertyRelative("bindings");
            bindings.ClearArray();
            AddBinding(bindings);
        }

        private static void AddBinding(SerializedProperty bindings)
        {
            var index = bindings.arraySize;
            bindings.InsertArrayElementAtIndex(index);

            var binding = bindings.GetArrayElementAtIndex(index);
            binding.FindPropertyRelative("kind").enumValueIndex = (int)RadialBindKind.LocalPosition;
            binding.FindPropertyRelative("channel").stringValue = "x";
            binding.FindPropertyRelative("value").floatValue = 0f;
            binding.FindPropertyRelative("materialSlot").intValue = 0;
        }

        private void SyncFoldouts(int count)
        {
            while (_foldouts.Count < count) _foldouts.Add(true);
            while (_foldouts.Count > count) _foldouts.RemoveAt(_foldouts.Count - 1);
        }
    }
}

#endif
