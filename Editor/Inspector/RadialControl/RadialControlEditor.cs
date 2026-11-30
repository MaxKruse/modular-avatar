#if MA_VRCSDK3_AVATARS

using System;
using System.Collections.Generic;
using System.Linq;
using nadena.dev.modular_avatar.core;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static nadena.dev.modular_avatar.core.editor.Localization;

namespace nadena.dev.modular_avatar.core.editor
{
    /// <summary>
    ///     Inspector for MA Radial Control, following MA's other inspectors: grouped fields in bordered
    ///     boxes, and a reorderable list of spokes that each holds a reorderable list of bindings with
    ///     per-row capture and remove actions.
    /// </summary>
    [CustomEditor(typeof(ModularAvatarRadialControl))]
    internal class RadialControlEditor : MAEditorBase
    {
        private static readonly string[] Axes = { "x", "y", "z" };
        private static readonly RadialBindKind[] Kinds = (RadialBindKind[]) Enum.GetValues(typeof(RadialBindKind));

        private readonly List<VisualElement> _spokeRows = new List<VisualElement>();

        private ListView _spokeList;
        private HelpBox _warning;
        private VisualElement _menuSettings;

        // The inspector is fully UIElements; MAEditorBase still requires the IMGUI entry point.
        protected override void OnInnerInspectorGUI()
        {
        }

        protected override VisualElement CreateInnerInspectorGUI()
        {
            serializedObject.Update();

            var root = new VisualElement { name = "root-box" };
            root.Add(new Label(G("radial_control.help").text) { style = { whiteSpace = WhiteSpace.Normal } });

            _warning = new HelpBox(string.Empty, HelpBoxMessageType.Info)
            {
                style = { display = DisplayStyle.None }
            };
            root.Add(_warning);

            root.Add(Group(G("radial_control.menu").text, MenuGroup()));
            root.Add(Group(G("radial_control.spokes").text, SpokesGroup()));

            return root;
        }

        private VisualElement MenuGroup()
        {
            var box = new VisualElement();
            box.Add(new PropertyField(serializedObject.FindProperty("parameter"),
                G("radial_control.parameter").text));

            var addMenuItemProp = serializedObject.FindProperty("addMenuItem");
            var addMenuItem = new PropertyField(addMenuItemProp, G("radial_control.add_menu_item").text);
            box.Add(addMenuItem);

            _menuSettings = new VisualElement { name = "menu-settings" };
            _menuSettings.Add(new PropertyField(serializedObject.FindProperty("menuLabel"),
                G("radial_control.menu_label").text));
            _menuSettings.Add(new PropertyField(serializedObject.FindProperty("menuIcon"),
                G("radial_control.menu_icon").text));
            SetVisible(_menuSettings, addMenuItemProp.boolValue);
            addMenuItem.RegisterValueChangeCallback(evt => SetVisible(_menuSettings, addMenuItemProp.boolValue));

            var automaticSpacing = new PropertyField(serializedObject.FindProperty("automaticSpacing"),
                G("radial_control.automatic_spacing").text);
            box.Add(automaticSpacing);
            automaticSpacing.RegisterValueChangeCallback(evt => UpdateAngleVisibility());

            box.Add(new PropertyField(serializedObject.FindProperty("wrapAround"),
                G("radial_control.wrap_around").text));
            return box;
        }

        private VisualElement SpokesGroup()
        {
            var box = new VisualElement();
            _spokeList = new ListView
            {
                name = "Spokes",
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                showBorder = true,
                selectionType = SelectionType.Single,
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
            };
            _spokeList.itemIndexChanged += (old, @new) =>
            {
                var spokes = serializedObject.FindProperty("spokes");
                spokes.MoveArrayElement(old, @new);
                serializedObject.ApplyModifiedProperties();
                RefreshSpokes();
            };
            box.Add(_spokeList);

            var addButton = Row();
            addButton.Add(new Button(AddSpoke) { text = G("radial_control.spoke.add").text });
            addButton.Add(Spacer());
            box.Add(addButton);

            RefreshSpokes();
            return box;
        }

        private void AddSpoke()
        {
            var spokes = serializedObject.FindProperty("spokes");
            var index = spokes.arraySize;
            spokes.InsertArrayElementAtIndex(index);

            var spoke = spokes.GetArrayElementAtIndex(index);
            spoke.FindPropertyRelative("label").stringValue = "Spoke " + (index + 1);
            spoke.FindPropertyRelative("angle").floatValue = Math.Max((index - 1) * 90f, 0f);

            var bindings = spoke.FindPropertyRelative("bindings");
            bindings.InsertArrayElementAtIndex(0);
            InitializeNewBinding(bindings.GetArrayElementAtIndex(0));

            serializedObject.ApplyModifiedProperties();
            RefreshSpokes();
        }

        private void RefreshSpokes()
        {
            if (_spokeList == null) return;

            var spokes = serializedObject.FindProperty("spokes");
            _spokeList.Clear();
            _spokeRows.Clear();
            for (var index = 0; index < spokes.arraySize; index++)
            {
                var row = CreateSpokeRow(index);
                _spokeList.Add(row);
                _spokeRows.Add(row);
            }
        }

        private VisualElement CreateSpokeRow(int index)
        {
            var spokes = serializedObject.FindProperty("spokes");
            var spoke = spokes.GetArrayElementAtIndex(index);

            var row = new VisualElement { name = "spoke-row" };
            row.style.paddingLeft = row.style.paddingRight = 4;
            row.style.paddingTop = row.style.paddingBottom = 4;

            var header = Row();
            header.Add(new PropertyField(spoke.FindPropertyRelative("label"),
                G("radial_control.spoke.label").text));

            var angle = new PropertyField(spoke.FindPropertyRelative("angle"),
                G("radial_control.spoke.angle").text) { name = "angle" };
            SetAngleVisibility(angle);
            header.Add(angle);
            header.Add(Spacer());

            var capture = new Button(() => CaptureSpoke(index))
            {
                text = G("radial_control.binding.capture").text,
                tooltip = G("radial_control.binding.capture.tooltip").text
            };
            var remove = new Button(() =>
            {
                spokes.DeleteArrayElementAtIndex(index);
                serializedObject.ApplyModifiedProperties();
                RefreshSpokes();
            }) { text = "×", style = { width = new Length(24) } };
            header.Add(capture);
            header.Add(remove);
            row.Add(header);

            var bindings = spoke.FindPropertyRelative("bindings");
            var bindingList = new ListView
            {
                name = "bindings",
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                showBorder = true,
                selectionType = SelectionType.Single,
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
            };
            bindingList.itemIndexChanged += (old, @new) =>
            {
                bindings.MoveArrayElement(old, @new);
                serializedObject.ApplyModifiedProperties();
                RefreshBindings(row, index);
            };
            row.Add(bindingList);

            var addBindingRow = Row();
            addBindingRow.Add(new Button(() =>
            {
                bindings.InsertArrayElementAtIndex(bindings.arraySize);
                InitializeNewBinding(bindings.GetArrayElementAtIndex(bindings.arraySize - 1));
                serializedObject.ApplyModifiedProperties();
                RefreshBindings(row, index);
            }) { text = G("radial_control.binding.add").text });
            addBindingRow.Add(Spacer());
            row.Add(addBindingRow);

            RefreshBindings(row, index);
            return row;
        }

        private void RefreshBindings(VisualElement spokeRow, int spokeIndex)
        {
            var bindings = serializedObject.FindProperty("spokes").GetArrayElementAtIndex(spokeIndex)
                .FindPropertyRelative("bindings");
            var list = spokeRow.Q<ListView>("bindings");
            list.Clear();
            for (var index = 0; index < bindings.arraySize; index++)
            {
                list.Add(CreateBindingRow(spokeIndex, index));
            }
        }

        private VisualElement CreateBindingRow(int spokeIndex, int bindingIndex)
        {
            var binding = serializedObject.FindProperty("spokes").GetArrayElementAtIndex(spokeIndex)
                .FindPropertyRelative("bindings").GetArrayElementAtIndex(bindingIndex);

            var row = new VisualElement { name = "binding-row" };
            row.style.paddingTop = row.style.paddingBottom = 2;

            // Kind, target, remove
            var top = Row();
            var kindProp = binding.FindPropertyRelative("kind");
            var kind = new DropdownField(G("radial_control.binding.kind").text)
            {
                choices = Kinds.Select(k => G($"radial_control.binding.kind.{k}").text).ToList()
            };
            kind.value = G($"radial_control.binding.kind.{(RadialBindKind) kindProp.enumValueIndex}").text;
            kind.RegisterValueChangedCallback(evt =>
            {
                kindProp.enumValueIndex = Math.Max(kind.choices.IndexOf(evt.newValue), 0);
                serializedObject.ApplyModifiedProperties();
                RebuildBindingRow(row, binding);
            });
            top.Add(kind);

            var target = new PropertyField(binding.FindPropertyRelative("target"),
                G("radial_control.binding.target").text);
            top.Add(target);
            target.RegisterValueChangeCallback(evt => RebuildBindingRow(row, binding));

            var remove = new Button(() =>
            {
                binding.DeleteArrayElementAtIndex(bindingIndex);
                serializedObject.ApplyModifiedProperties();
                RefreshBindings(row.parent.parent, spokeIndex);
            }) { text = "×", style = { width = new Length(24) } };
            top.Add(remove);
            row.Add(top);

            // Slot, channel, value
            var bottom = Row();
            var slotProp = binding.FindPropertyRelative("materialSlot");
            var slot = new IntegerField(G("radial_control.binding.material_slot").text);
            slot.SetValueWithoutNotify(slotProp.intValue);
            slot.style.display = IsShaderKind(kindProp) ? DisplayStyle.Flex : DisplayStyle.None;
            slot.RegisterValueChangedCallback(evt =>
            {
                slotProp.intValue = evt.newValue;
                serializedObject.ApplyModifiedProperties();
                RebuildBindingRow(row, binding);
            });
            bottom.Add(slot);

            var channel = new VisualElement { name = "channel" };
            channel.style.flexGrow = 1;
            FillChannel(channel, binding);
            bottom.Add(channel);

            var valueProp = binding.FindPropertyRelative("value");
            var value = new FloatField(G("radial_control.binding.value").text);
            value.SetValueWithoutNotify(valueProp.floatValue);
            value.RegisterValueChangedCallback(evt =>
            {
                valueProp.floatValue = evt.newValue;
                serializedObject.ApplyModifiedProperties();
            });
            bottom.Add(value);
            row.Add(bottom);

            return row;
        }

        /// <summary>
        ///     Re-derives the channel control and slot visibility for a row after its kind or target changed.
        /// </summary>
        private void RebuildBindingRow(VisualElement row, SerializedProperty binding)
        {
            var kindProp = binding.FindPropertyRelative("kind");
            var slot = row.Q<IntegerField>();
            if (slot != null) slot.style.display = IsShaderKind(kindProp) ? DisplayStyle.Flex : DisplayStyle.None;
            FillChannel(row.Q<VisualElement>("channel"), binding);
        }

        private static void FillChannel(VisualElement host, SerializedProperty binding)
        {
            host.Clear();

            var channelProp = binding.FindPropertyRelative("channel");
            if (!TryGetChannelOptions(binding, out var options))
            {
                host.Add(new PropertyField(channelProp, G("radial_control.binding.channel").text));
                return;
            }

            var current = channelProp.stringValue;
            if (string.IsNullOrEmpty(current) || !options.Contains(current))
            {
                options.Add(current);
            }

            var dropdown = new DropdownField(G("radial_control.binding.channel").text) { choices = options };
            dropdown.value = current;
            dropdown.RegisterValueChangedCallback(evt => channelProp.stringValue = evt.newValue);
            host.Add(dropdown);
        }

        private static bool IsShaderKind(SerializedProperty kindProp)
        {
            return kindProp.enumValueIndex is (int) RadialBindKind.ShaderFloat or (int) RadialBindKind.ShaderColor;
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
            SetWarning(captured == spoke.Bindings.Count
                ? null
                : string.Format(G("radial_control.binding.capture_partial").text, captured, spoke.Bindings.Count));

            serializedObject.Update();
            RefreshSpokes();
        }

        private void SetWarning(string message)
        {
            if (message == null)
            {
                _warning.style.display = DisplayStyle.None;
                return;
            }

            _warning.text = message;
            _warning.messageType = HelpBoxMessageType.Info;
            _warning.style.display = DisplayStyle.Flex;
        }

        private void UpdateAngleVisibility()
        {
            foreach (var row in _spokeRows)
            {
                var angle = row.Q<PropertyField>("angle");
                if (angle != null) SetAngleVisibility(angle);
            }
        }

        private void SetAngleVisibility(PropertyField angle)
        {
            angle.style.display = serializedObject.FindProperty("automaticSpacing").boolValue
                ? DisplayStyle.None
                : DisplayStyle.Flex;
        }

        /// <summary>
        ///     Offers a dropdown of valid channels when the binding's target is set up well enough to
        ///     inspect; otherwise the channel is a free-form string.
        /// </summary>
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

        private static void InitializeNewBinding(SerializedProperty binding)
        {
            binding.FindPropertyRelative("kind").enumValueIndex = (int) RadialBindKind.LocalPosition;
            binding.FindPropertyRelative("channel").stringValue = "x";
            binding.FindPropertyRelative("value").floatValue = 0f;
            binding.FindPropertyRelative("materialSlot").intValue = 0;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement { name = "row" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = row.style.marginBottom = 1;
            return row;
        }

        private static VisualElement Spacer()
        {
            return new VisualElement { style = { flexGrow = 1 } };
        }

        /// <summary>
        ///     A bordered group box with a bold heading, styled like MA's UXML group boxes.
        /// </summary>
        private static VisualElement Group(string header, params VisualElement[] content)
        {
            var box = new VisualElement { name = "group-box" };
            box.style.marginTop = box.style.marginBottom = 4;
            box.style.paddingTop = box.style.paddingRight = 4;
            box.style.paddingBottom = box.style.paddingLeft = 4;
            box.style.borderTopWidth = box.style.borderRightWidth = 3;
            box.style.borderBottomWidth = box.style.borderLeftWidth = 3;
            box.style.borderLeftColor = box.style.borderTopColor = new Color(0, 1, 0, 0.2f);
            box.style.borderRightColor = box.style.borderBottomColor = new Color(0, 1, 0, 0.2f);
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = 4;
            box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 4;

            if (header != null)
            {
                box.Add(new Label(header));
            }

            foreach (var element in content)
            {
                box.Add(element);
            }

            return box;
        }

        private static void SetVisible(VisualElement element, bool visible)
        {
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}

#endif
