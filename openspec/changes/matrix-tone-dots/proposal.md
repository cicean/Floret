# Proposal

## Why

In the Matrix filter's surface look (`matrix-surface-rain`) the code is placed from the Quest environment depth. Meta's depth has no data on moving people and is unreliable on small, near things, so a person or a face in view gets no surface rain and shows no shading. Up close, the wearer sees a flat, plain area where the face is.

The user's reference, [reference-face-halftone.png](reference-face-halftone.png), shows the look wanted for close faces: a face drawn as fine green dots, dense where the light is strong (forehead, nose bridge, cheeks) and sparse in shadow (eye sockets, under the nose, mouth corners), on a black ground, with thin vertical rain only in the background. The volume of the face comes from the **light and shade of the camera picture**, not from depth, so it can be made where depth is missing.

This change is a **proposal only**. The user chose not to build it yet; nothing is implemented. It is written so it can be picked up later.

Scope: the Matrix filter only. No other filter, scene or asset is touched.

## What changes

1. **Tone dots.** A new layer draws fine green dots on a screen-pixel grid. The chance that a dot is drawn at a pixel follows the local brightness of the passthrough picture after a local-contrast stretch and a darkening of mid-tones, so lit parts are dense and shaded parts are nearly black.
2. **Where it applies.** No person or face recognition. A pixel uses tone dots instead of code when (a) the depth is missing or unstable there, or (b) the measured surface is very near (about 1.2 m, to be tuned). The change from code to dots is a smooth blend over distance and over the confidence of the depth.
3. **Finer when nearer.** Dot size goes down with the nearness of the surface to about one screen pixel at close range.
4. **Rain stays on the background.** Where the depth is good the surface rain keeps running, so a face of dots sits in front of a wall of rain, as in the reference.

## Not in this change

- No person, face, body or animal detection, masks or boxes (the user dropped these earlier).
- No change to the surface rain, the structure lines, the entering effect, or any other filter.
- No use of the depth for the dots' brightness.
- No attempt to make the dots stick to the skin when the person moves (see limits).

## Limits and risks

- Dots are fixed to the screen, so they shimmer like film grain when the person or the head moves. With very fine dots this should read as grain, not as lag. It cannot be made skin-fixed without depth or tracking.
- Only the camera's field of view has a picture; outside it no dots are drawn.
- Missing depth is not only people. Other areas without depth (glass, black or shiny surfaces, far edges) would also turn to dots and need checking on the device.
- The picture is darker overall, because the ground between dots is black.
- Sensor noise and low light make dim faces blotchy; the contrast stretch must not amplify it.
- Cost: one more passthrough sample and a hash per pixel; must keep the 66 fps target of `matrix-surface-rain`, which is not yet met in all scenes (47 to 63 fps measured).
