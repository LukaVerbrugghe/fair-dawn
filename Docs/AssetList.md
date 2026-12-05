# Fair Dawn – Asset List (command post)

First draft of every image and sound the command post needs. Sizes are proposals and are checked in the first feel-test (roadmap step 1). Built to the layout in the GDD ("Command post layout, version 1") and the mood in the World Bible ("Tone and feeling").

## Conventions

- Pixel art at a native resolution of 480×270, scaled 4× to 1920×1080 with a pixel-perfect camera. All sizes below are native pixels.
- Every control is a separate file, so panels can later get more depth without redoing the controls.
- Moving parts are separate sprites with a fixed pivot. Code rotates wheels and dials, so one sprite is enough.
- PNG with transparent background. Names in snake\_case, with a prefix per area.
- Palette: limited and shared by all panels. Decided in the art direction session. Warm paper tones only for cards and letters.
- Code-generated means no drawing is needed.

## Panel and frame

| Asset | File name | Size | Parts | Notes |
| --- | --- | --- | --- | --- |
| Command post background | cp\_background | 480×270 | 1 | Frame, rivets, rust, dark. No controls in it. |
| Persistent frame bar | frame\_bar | 480×24 | 1 | Holds clock, meter, hull, lamp. |
| Clock face and hands | frame\_clock, frame\_hand\_hour, frame\_hand\_min | 24×24 / 2 hands | 3 | Hands rotate by code. |
| Alert meter and needle | frame\_alert, frame\_alert\_needle | 40×16 / needle | 2 | Needle moves by code. |
| Hull gauge | frame\_hull | 32×16 | 1 + fill | Fill bar by code. |
| Panel arrows | frame\_arrow\_up, frame\_arrow\_down | 16×16 | 2 states each | Normal and pressed. |

## Lamps

| Asset | File name | Size | Parts | Notes |
| --- | --- | --- | --- | --- |
| Message lamps | lamp\_red, lamp\_yellow, lamp\_green | 8×8 | on and off each | Used in the frame and on the intercom. |
| Lamp cage | lamp\_cage | 12×12 | 1 | Caged ship lamp look, on top of each lamp. |
| Ambient light | cp\_light\_overlay | 480×270 | 1 | Dark vignette with warm pools of light. Can be code-generated. |

## Printers and tube

| Asset | File name | Size | Parts | Notes |
| --- | --- | --- | --- | --- |
| Intercom printer body | intercom\_body | 96×80 | 1 | Left side, large. |
| Intercom paper output | intercom\_paper | 48×32 | 4 frames | Paper feeding out. |
| Card printer body | printer\_body | 96×80 | 1 | Right side, large. |
| Print lever | printer\_lever | 16×40 | 2 positions | Pulled and released. One pull prints one card. |
| Card output slot | printer\_slot | 48×16 | 3 frames | Card sliding out. |
| Pneumatic tube | tube\_pipe | 24×64 | 1 | Always visible. Two tubes, one per destination (gun house and magazine), same sprite. |
| Tube capsule and indicator | tube\_capsule, tube\_indicator | 8×16 / 8×8 | 2 | Shows a card in transit. One indicator per tube. |

## Work zone

| Asset | File name | Size | Parts | Notes |
| --- | --- | --- | --- | --- |
| Chart frame | chart\_frame | 240×150 | 1 | Border of the work zone. |
| Grid, land and sea | (none) |  |  | Code-generated from a simple map image. |
| Bearing lines, ruler line | (none) |  |  | Code-drawn. |
| Chart markers | marker\_ship, marker\_observer, marker\_target, marker\_impact | 8×8 | 1 each |  |
| Scratch pad | scratch\_pad | 48×64 | 1 | Handwriting uses a font. |

## Fire-control computer

| Asset | File name | Size | Parts | Notes |
| --- | --- | --- | --- | --- |
| Computer panel | calc\_body | 480×90 | 1 | Bottom strip, large. |
| Digit ring | calc\_ring | 16×28 (to verify in the feel-test) | 10 digit positions | One ring, the digit strip scrolls by code. Three rings for bearing, five for range. |
| Wheel | calc\_wheel | 24×24 | 1 | Used for wind speed and the two corrections. Rotates by code. |
| Rotary dial | calc\_dial | 24×24 | 1 | Wind direction, with a compass face. |
| Selector knob | calc\_knob | 20×20 | 1 | Shell type, three positions. |
| Charge lever | calc\_lever | 16×32 | 3 positions | Number of charges. |
| Red charge lamp | lamp\_red (reused) |  |  | Lights when the charge is too little. |
| Low/high switch | calc\_switch | 12×20 | 2 states |  |

## Drawers and flaps

| Asset | File name | Size | Parts | Notes |
| --- | --- | --- | --- | --- |
| Drawer front | drawer\_front | 32×64 | closed and open | One design, reused for stamps and rulebook. |
| Stamps | stamp\_accept, stamp\_refuse | 24×24 | 2 | With a stamped mark sprite for each. |
| Rulebook | rulebook\_cover | 40×56 | 1 | Pages are text rendered by code. |
| Ruler and markers flap | flap\_tools | 32×32 | closed and open |  |
| Bin | bin | 24×32 | 1 |  |

## Cards and letters

| Asset | File name | Size | Parts | Notes |
| --- | --- | --- | --- | --- |
| Blank card | card\_blank | 64×40 | 1 | Yellowed paper tone. Fields filled by code. |
| Letterhead per sender | head\_superior, head\_aurora, head\_senate, head\_empress, head\_court | 64×12 | 5 | Fax variant later, if it is chosen. |
| Seal per sender | seal\_superior, seal\_aurora, seal\_senate, seal\_empress, seal\_court | 16×16 | 5 | Plus a few forged variants for the orders desk. |
| Signatures | sig\_01 and up | 32×8 | about 10 to start | Names from the Aurora pool. Handwriting font may replace most. |
| Order letter background | letter\_blank | 96×120 | 1 | For longer letters. |

## Sound (important: the feel of the controls)

| Sound | Used for |
| --- | --- |
| Key click | each click of a digit ring |
| Wheel tick | each notch of a wheel or dial |
| Lever clunk | charge lever, print lever, switch |
| Printer chatter | intercom and card printer |
| Tube whoosh and thunk | card sent and received |
| Stamp thump | accept and refuse |
| Drawer slide | opening and closing |
| Lamp click | message lamp turning on |
| Creaking and sighing | ambient loop for the ship |
| Low hum | engine and machinery bed |

## Not yet covered

- Magazine, gun house, director and other panels. These get their own lists once the command post feel-test is done.
- Final palette, to be decided in the art direction session.
- Whether the intercom printer becomes a fax machine (changes the look and sound only).
