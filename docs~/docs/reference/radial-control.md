# Radial Control

The Radial Control component turns a VRChat radial puppet (the round dial in the expressions menu) into a keyframed
blend of your avatar's values, without recording any animations, building any blend trees, or touching an animator
controller.

## When should I use it?

Use it when you want one dial that sweeps something on your avatar continuously: the scale of a bone, a blendshape
preset, a material's hue, or several of those at once. Each position on the dial is a **spoke**, and each spoke
declares the values you want at that point. Between spokes, values interpolate.

If you want to switch whole objects or materials on and off between a few options, use a
[Menu Item](menu-item) toggle with [Object Toggle](reaction/object-toggle) instead. Radial Control
is for continuous values.

## How do I use it?

1. Put the component on the object that represents the control. To have the dial appear in your expressions menu, put
   it inside your menu hierarchy - that is, as a child of the object carrying an [MA Menu Installer](menu-installer),
   next to the [Menu Item](menu-item) components of the page where the dial should show up.
2. Add a spoke for the first position of the dial. Set up its bindings - what should be animated (Type, Object,
   Channel) - and set each binding's **Value** to what the avatar should have at that point of the dial.
3. Add the next spoke and set its values for the next position of the dial. Pose the avatar to the target state and
   read the values off the transform, blendshape or material GUIs where you need them.
4. Repeat for as many spokes as the dial should have. With **Space spokes evenly** on, the order of the list sets
   positions around the dial; with it off, each spoke's Angle in degrees places it.

At build time Modular Avatar generates everything: one animation clip per spoke, a 1D blend tree driven by the dial
parameter, the animator and expression parameters, and the menu control itself. The dial's parameter is created for
you if you leave the Parameter field empty; name it if you want to drive the same values from another control.

## Binding types

| Type | Object | Channel | Notes |
| ---- | ------ | ------- | ----- |
| Local position / Local rotation / Local scale | The object to move, turn or resize | x, y or z | Rotations are recorded as eulers |
| Blendshape weight | The mesh with the blendshape | blendshape name | Values use the same 0-100 range as the inspector |
| Material float | The renderer that uses the material | shader property | Slot selects which material on the renderer |
| Material color | The renderer that uses the material | shader property plus `.r`, `.g`, `.b` or `.a` | Add one binding per channel you want to animate |
| Component property | Any component | serialized property name | Advanced; numeric properties only |

## Things to know

- **The dial itself always runs from 0.0 to 1.0.** That is how VRChat radial puppets work. Your values are
  whatever you set in each binding's Value field, so a bone can scale from 0.5 to 3 even though the dial reports
  0 to 1.
- **Wrap around** blends the last spoke back into the first, which is what you want for a dial that has no end
  (hue, a fan's rotation). Turn it off for a control that has distinct ends (a slider-like sweep).
- **Material properties depend on your shader.** With Poiyomi, mark the property as Animated (A) before locking the
  material, and re-select the property in the component after you lock - locked and renamed materials expose different
  property names. lilToon packs hue/saturation/brightness into one vector, so animate its `.x` channel. Texture slots
  cannot be animated at all.
- **The parameter is a synced float.** Modular Avatar registers it for you; if the dial is only used locally, set it to
  local-only or not-synced on an [MA Parameters](parameters) component to save sync space.
- Two Radial Controls (or a Radial Control and another tool) driving the same value will fight over it; the last one
  applied in the animator wins.

## Limitations

- VRChat only. Resonite and standalone builds ignore this component.
- Values interpolate linearly; there are no per-spoke easing curves or timing. Anything that changes over *time* still
  needs [Merge Animator](merge-animator).
- GameObject on/off states are not a continuous value and are not supported here; use Object Toggle.
