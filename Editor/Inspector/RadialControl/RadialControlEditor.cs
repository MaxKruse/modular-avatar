#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static nadena.dev.modular_avatar.core.editor.Localization;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Inspector for MA Radial Control, following MA's menu inspector style (MenuPreviewGUI): one
    ///     helpBox panel per spoke, each containing one helpBox panel per binding, with native full-width
    ///     property rows inside.
    /// </summary>
    [CustomEditor(typeof(ModularAvatarRadialControl))]
    [CanEditMultipleObjects]
    internal class RadialControlEditor : MAEditorBase
    {
        private static readonly RadialBindKind[] Kinds = (RadialBindKind[]) Enum.GetValues(typeof(RadialBindKind));

        private string _captureWarning;

        private GUIContent[] _kindContents;
        private string _cachedLanguage;

        protected override void OnInnerInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField(G("radial_control.help"), EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
            DrawMenuSettings();
            EditorGUILayout.Space();
            DrawSpokes();

            if (!string.IsNullOrEmpty(_captureWarning))
            {
                EditorGUILayout.HelpBox(_captureWarning, MessageType.Info);
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawMenuSettings()
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("parameter"), G("radial_control.parameter"));

            var addMenuItem = serializedObject.FindProperty("addMenuItem");
            EditorGUILayout.PropertyField(addMenuItem, G("radial_control.add_menu_item"));

            if (addMenuItem.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("menuLabel"),
                    G("radial_control.menu_label"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("menuIcon"),
                    G("radial_control.menu_icon"));
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.PropertyField(serializedObject.FindProperty("automaticSpacing"),
                G("radial_control.automatic_spacing"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("wrapAround"),
                G("radial_control.wrap_around"));
        }

        private void DrawSpokes()
        {
            var spokes = serializedObject.FindProperty("spokes");

            for (var index = 0; index < spokes.arraySize; index++)
            {
                DrawSpoke(index, spokes.GetArrayElementAtIndex(index));
            }

            if (GUILayout.Button(G("radial_control.spoke.add").text))
            {
                AddSpoke(spokes);
            }
        }

        private void AddSpoke(SerializedProperty spokes)
        {
            spokes.InsertArrayElementAtIndex(spokes.arraySize);

            var spoke = spokes.GetArrayElementAtIndex(spokes.arraySize - 1);
            spoke.FindPropertyRelative("label").stringValue = "Spoke " + spokes.arraySize;
            spoke.FindPropertyRelative("angle").floatValue = Math.Max((spokes.arraySize - 2) * 90f, 0f);

            var bindings = spoke.FindPropertyRelative("bindings");
            bindings.InsertArrayElementAtIndex(0);
            InitializeNewBinding(bindings.GetArrayElementAtIndex(0));

            _captureWarning = null;
        }

        private void DrawSpoke(int index, SerializedProperty spoke)
        {
            var spokes = serializedObject.FindProperty("spokes");

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            GUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(spoke.FindPropertyRelative("label"), GUIContent.none, GUILayout.Width(140));
            if (!serializedObject.FindProperty("automaticSpacing").boolValue)
            {
                EditorGUILayout.PropertyField(spoke.FindPropertyRelative("angle"), G("radial_control.spoke.angle"),
                    GUILayout.Width(130));
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button(G("radial_control.binding.capture").text))
            {
                CaptureSpoke(index);
            }

            if (GUILayout.Button("×", GUILayout.Width(20)))
            {
                spokes.DeleteArrayElementAtIndex(index);
                _captureWarning = null;
            }

            GUILayout.EndHorizontal();

            DrawBindings(spoke);

            EditorGUILayout.EndVertical();
        }

        private void DrawBindings(SerializedProperty spoke)
        {
            var bindings = spoke.FindPropertyRelative("bindings");

            for (var index = 0; index < bindings.arraySize; index++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(2);
                DrawBinding(index, bindings.GetArrayElementAtIndex(index));
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            GUILayout.Space(2);
            if (GUILayout.Button(G("radial_control.binding.add").text))
            {
                bindings.InsertArrayElementAtIndex(bindings.arraySize);
                InitializeNewBinding(bindings.GetArrayElementAtIndex(bindings.arraySize - 1));
            }

            GUILayout.EndHorizontal();
        }

        private void DrawBinding(int index, SerializedProperty binding)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            var kindProp = binding.FindPropertyRelative("kind");

            GUILayout.BeginHorizontal();
            var kindIndex = EditorGUILayout.Popup(G("radial_control.binding.kind"), kindProp.enumValueIndex,
                KindContents());
            if (kindIndex != kindProp.enumValueIndex)
            {
                kindProp.enumValueIndex = kindIndex;
            }

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("×", GUILayout.Width(20)))
            {
                binding.DeleteArrayElementAtIndex(index);
            }

            GUILayout.EndHorizontal();

            EditorGUILayout.PropertyField(binding.FindPropertyRelative("target"), G("radial_control.binding.target"));

            var isShader = IsShaderKind(kindProp.enumValueIndex);
            if (isShader)
            {
                EditorGUILayout.PropertyField(binding.FindPropertyRelative("materialSlot"),
                    G("radial_control.binding.material_slot"));
            }

            DrawChannel(binding);
            EditorGUILayout.PropertyField(binding.FindPropertyRelative("value"), G("radial_control.binding.value"));

            EditorGUILayout.EndVertical();
        }

        /// <summary>
        ///     Offers a popup of valid channels when the binding's target is set up well enough to
        ///     inspect; otherwise the channel is a free-form string.
        /// </summary>
        private static void DrawChannel(SerializedProperty binding)
        {
            var channel = binding.FindPropertyRelative("channel");

            if (!TryGetChannelOptions(binding, out var options))
            {
                EditorGUILayout.PropertyField(channel, G("radial_control.binding.channel"));
                return;
            }

            var selected = Mathf.Max(options.IndexOf(channel.stringValue), 0);
            var picked = EditorGUILayout.Popup(G("radial_control.binding.channel"), selected, options.ToArray());

            if (picked >= 0 && picked < options.Count && options[picked] != channel.stringValue)
            {
                channel.stringValue = options[picked];
            }
        }

        private static bool TryGetChannelOptions(SerializedProperty binding, out List<string> options)
        {
            options = null;

            var kind = (RadialBindKind) binding.FindPropertyRelative("kind").enumValueIndex;
            switch (kind)
            {
                case RadialBindKind.LocalPosition:
                case RadialBindKind.LocalEulerAngles:
                case RadialBindKind.LocalScale:
                    options = new List<string>(Axes);
                    return true;
            }

            var go = binding.FindPropertyRelative("target.targetObject").objectReferenceValue as GameObject;
            if (go == null) return false;

            switch (kind)
            {
                case RadialBindKind.BlendshapeWeight:
                    if (!go.TryGetComponent<SkinnedMeshRenderer>(out var smr)) return false;
                    options = RadialCurveBuilder.BlendshapeNames(smr);
                    return options.Count > 0;

                case RadialBindKind.ShaderFloat:
                case RadialBindKind.ShaderColor:
                    var renderer = go.GetComponent<Renderer>();
                    if (renderer == null) return false;
                    options = RadialCurveBuilder.ShaderProperties(renderer,
                        binding.FindPropertyRelative("materialSlot").intValue,
                        kind == RadialBindKind.ShaderColor);
                    return options.Count > 0;

                default:
                    return false;
            }
        }

        private static readonly string[] Axes = { "x", "y", "z" };

        private static bool IsShaderKind(int enumValueIndex)
        {
            return enumValueIndex is (int) RadialBindKind.ShaderFloat or (int) RadialBindKind.ShaderColor;
        }

        private void CaptureSpoke(int index)
        {
            serializedObject.ApplyModifiedProperties();

            var component = (ModularAvatarRadialControl) target;
            var spoke = component.Spokes[index];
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

            serializedObject.Update();
            Repaint();
        }

        private static void InitializeNewBinding(SerializedProperty binding)
        {
            binding.FindPropertyRelative("kind").enumValueIndex = (int) RadialBindKind.LocalPosition;
            binding.FindPropertyRelative("channel").stringValue = "x";
            binding.FindPropertyRelative("value").floatValue = 0f;
            binding.FindPropertyRelative("materialSlot").intValue = 0;
        }

        private GUIContent[] KindContents()
        {
            var language = Localization.GetSelectedLocalization();
            if (_kindContents == null || _cachedLanguage != language)
            {
                _kindContents = new GUIContent[Kinds.Length];
                for (var i = 0; i < Kinds.Length; i++)
                {
                    _kindContents[i] = G($"radial_control.binding.kind.{Kinds[i]}");
                }

                _cachedLanguage = language;
            }

            return _kindContents;
        }
    }
}

#endif
