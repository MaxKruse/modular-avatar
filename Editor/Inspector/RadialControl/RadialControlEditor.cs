#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using static nadena.dev.modular_avatar.core.editor.Localization;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Inspector for MA Radial Control, following MA's ReorderableList house style (see
    ///     BlendshapeSyncEditor): the spokes are a draggable list with column headers, and the selected
    ///     spoke's bindings are a second draggable list underneath.
    /// </summary>
    [CustomEditor(typeof(ModularAvatarRadialControl))]
    [CanEditMultipleObjects]
    internal class RadialControlEditor : MAEditorBase
    {
        private const float SpokeRowHeight = 22f;
        private const float BindingRowHeight = 38f;
        private const float RemoveButtonWidth = 18f;

        private static readonly string[] Axes = { "x", "y", "z" };
        private static readonly RadialBindKind[] Kinds = (RadialBindKind[]) Enum.GetValues(typeof(RadialBindKind));

        private ReorderableList _spokesList;
        private ReorderableList _bindingsList;

        private int _selectedSpoke = -1;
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

            EnsureSpokesList();
            _spokesList.DoLayoutList();
            DrawBindingsOfSelectedSpoke();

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

        private void EnsureSpokesList()
        {
            var spokes = serializedObject.FindProperty("spokes");
            if (_spokesList != null && _spokesList.serializedProperty == spokes) return;

            _spokesList = new ReorderableList(serializedObject, spokes, true, true, true, true)
            {
                elementHeight = SpokeRowHeight,
            };
            _spokesList.drawHeaderCallback = DrawSpokesHeader;
            _spokesList.drawElementCallback = DrawSpokeRow;
            _spokesList.onAddCallback = AddSpoke;
            _spokesList.onSelectCallback = _ => _bindingsList = null;
            _selectedSpoke = -1;
        }

        private void AddSpoke(ReorderableList list)
        {
            var spokes = list.serializedProperty;
            spokes.InsertArrayElementAtIndex(spokes.arraySize);

            var spoke = spokes.GetArrayElementAtIndex(spokes.arraySize - 1);
            spoke.FindPropertyRelative("label").stringValue = "Spoke " + spokes.arraySize;
            spoke.FindPropertyRelative("angle").floatValue = Math.Max((spokes.arraySize - 2) * 90f, 0f);

            var bindings = spoke.FindPropertyRelative("bindings");
            bindings.InsertArrayElementAtIndex(0);
            InitializeNewBinding(bindings.GetArrayElementAtIndex(0));

            _bindingsList = null;
        }

        private void DrawSpokesHeader(Rect rect)
        {
            ComputeSpokeRects(rect, out var label, out var angle, out _, out _);
            EditorGUI.LabelField(label, G("radial_control.spoke.label").text);
            if (!serializedObject.FindProperty("automaticSpacing").boolValue)
            {
                EditorGUI.LabelField(angle, G("radial_control.spoke.angle").text);
            }
        }

        private void DrawSpokeRow(Rect rect, int index, bool isActive, bool isFocused)
        {
            rect.height -= 2;
            rect.y += 1;

            var spokes = _spokesList.serializedProperty;
            var spoke = spokes.GetArrayElementAtIndex(index);
            ComputeSpokeRects(rect, out var label, out var angle, out var capture, out var remove);

            using (new ZeroIndentScope())
            {
                EditorGUI.PropertyField(label, spoke.FindPropertyRelative("label"), GUIContent.none);
                if (!serializedObject.FindProperty("automaticSpacing").boolValue)
                {
                    EditorGUI.PropertyField(angle, spoke.FindPropertyRelative("angle"), GUIContent.none);
                }

                if (GUI.Button(capture, G("radial_control.binding.capture").text))
                {
                    CaptureSpoke(index);
                }

                if (GUI.Button(remove, "×"))
                {
                    spokes.DeleteArrayElementAtIndex(index);
                    _bindingsList = null;
                    if (_selectedSpoke >= spokes.arraySize) _selectedSpoke = spokes.arraySize - 1;
                }
            }
        }

        private static void ComputeSpokeRects(Rect row, out Rect label, out Rect angle, out Rect capture,
            out Rect remove)
        {
            var captureWidth = 155f;
            remove = new Rect(row.xMax - RemoveButtonWidth, row.y, RemoveButtonWidth, row.height);
            capture = new Rect(remove.x - captureWidth, row.y, captureWidth, row.height);
            angle = new Rect(capture.x - 55f, row.y, 55f, row.height);
            label = new Rect(row.x, row.y, angle.x - row.x - 4, row.height);
        }

        private void DrawBindingsOfSelectedSpoke()
        {
            var spokes = serializedObject.FindProperty("spokes");
            if (spokes.arraySize == 0) return;

            if (_selectedSpoke < 0) _selectedSpoke = _spokesList.selectedIndices.Count > 0
                ? _spokesList.selectedIndices[0]
                : 0;
            if (_selectedSpoke >= spokes.arraySize) _selectedSpoke = spokes.arraySize - 1;

            var spoke = spokes.GetArrayElementAtIndex(_selectedSpoke);
            var bindings = spoke.FindPropertyRelative("bindings");

            if (_bindingsList == null || _bindingsList.serializedProperty != bindings)
            {
                _bindingsList = new ReorderableList(serializedObject, bindings, true, true, true, true)
                {
                    elementHeight = BindingRowHeight,
                };
                _bindingsList.drawHeaderCallback = DrawBindingsHeader;
                _bindingsList.drawElementCallback = DrawBindingRow;
                _bindingsList.onAddCallback = AddBinding;
            }

            EditorGUILayout.LabelField(G("radial_control.bindings").text + " (" +
                                       (string.IsNullOrEmpty(spoke.FindPropertyRelative("label").stringValue)
                                           ? string.Format(G("radial_control.spoke").text, _selectedSpoke + 1)
                                           : spoke.FindPropertyRelative("label").stringValue) + ")",
                EditorStyles.boldLabel);
            _bindingsList.DoLayoutList();
        }

        private void AddBinding(ReorderableList list)
        {
            var bindings = list.serializedProperty;
            bindings.InsertArrayElementAtIndex(bindings.arraySize);
            InitializeNewBinding(bindings.GetArrayElementAtIndex(bindings.arraySize - 1));
        }

        private void DrawBindingsHeader(Rect rect)
        {
            ComputeBindingRects(new Rect(rect.x, rect.y, rect.width, 18f), out var kind, out var target, out _);
            EditorGUI.LabelField(kind, G("radial_control.binding.kind").text);
            EditorGUI.LabelField(target, G("radial_control.binding.target").text);
        }

        private void DrawBindingRow(Rect rect, int index, bool isActive, bool isFocused)
        {
            rect.height -= 2;
            rect.y += 1;

            var binding = _bindingsList.serializedProperty.GetArrayElementAtIndex(index);
            var kindProp = binding.FindPropertyRelative("kind");
            var isShader = IsShaderKind(kindProp.enumValueIndex);

            var lineOne = new Rect(rect.x, rect.y, rect.width, rect.height / 2f);
            var lineTwo = new Rect(rect.x, lineOne.yMax, rect.width, rect.height / 2f);
            ComputeBindingRects(lineOne, out var kind, out var target, out var remove);
            ComputeBindingRects(lineTwo, isShader, out var slot, out var channel, out var value);

            using (new ZeroIndentScope())
            {
                var kindIndex = EditorGUI.Popup(kind, G("radial_control.binding.kind"),
                    kindProp.enumValueIndex, KindContents());
                if (kindIndex != kindProp.enumValueIndex)
                {
                    kindProp.enumValueIndex = kindIndex;
                }

                EditorGUI.PropertyField(target, binding.FindPropertyRelative("target"), GUIContent.none);

                if (GUI.Button(remove, "×"))
                {
                    _bindingsList.serializedProperty.DeleteArrayElementAtIndex(index);
                }

                if (isShader)
                {
                    EditorGUI.PropertyField(slot, binding.FindPropertyRelative("materialSlot"),
                        G("radial_control.binding.material_slot"));
                }

                DrawChannelPopup(channel, binding);
                EditorGUI.PropertyField(value, binding.FindPropertyRelative("value"),
                    G("radial_control.binding.value"));
            }
        }

        private static void ComputeBindingRects(Rect line, out Rect kind, out Rect target, out Rect remove)
        {
            ComputeBindingRects(line, false, out kind, out target, out remove, out _, out _, out _);
        }

        private static void ComputeBindingRects(Rect line, bool showSlot, out Rect slot, out Rect channel,
            out Rect value)
        {
            ComputeBindingRects(line, showSlot, out _, out _, out _, out slot, out channel, out value);
        }

        private static void ComputeBindingRects(Rect line, bool showSlot, out Rect kind, out Rect target,
            out Rect remove, out Rect slot, out Rect channel, out Rect value)
        {
            const float slotWidth = 80f;
            const float kindWidth = 130f;
            const float valueWidth = 95f;

            remove = new Rect(line.xMax - RemoveButtonWidth, line.y, RemoveButtonWidth, line.height);
            kind = new Rect(line.x, line.y, kindWidth, line.height);
            target = new Rect(kind.xMax, line.y, remove.x - kind.xMax, line.height);
            value = new Rect(remove.x - valueWidth, line.y, valueWidth, line.height);
            slot = showSlot
                ? new Rect(line.x, line.y, slotWidth, line.height)
                : new Rect(line.x, line.y, 0f, line.height);
            var channelStart = showSlot ? slot.xMax : line.x;
            channel = new Rect(channelStart, line.y, value.x - channelStart, line.height);
        }

        private static bool IsShaderKind(int enumValueIndex)
        {
            return enumValueIndex is (int) RadialBindKind.ShaderFloat or (int) RadialBindKind.ShaderColor;
        }

        /// <summary>
        ///     Offers a popup of valid channels when the binding's target is set up well enough to
        ///     inspect; otherwise the channel is a free-form string.
        /// </summary>
        private static void DrawChannelPopup(Rect rect, SerializedProperty binding)
        {
            var channel = binding.FindPropertyRelative("channel");

            if (!TryGetChannelOptions(binding, out var options))
            {
                EditorGUI.PropertyField(rect, channel, G("radial_control.binding.channel"));
                return;
            }

            var selected = Mathf.Max(options.IndexOf(channel.stringValue), 0);
            var picked = EditorGUI.Popup(rect, G("radial_control.binding.channel").text, selected,
                options.ToArray());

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

    [CustomPropertyDrawer(typeof(RadialBindKind))]
    internal class RadialBindKindDrawer : EnumDrawer<RadialBindKind>
    {
        protected override string localizationPrefix => "radial_control.binding.kind";
    }
}

#endif
