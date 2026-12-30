#ifndef ZX_HERO_LINE_INCLUDED
#define ZX_HERO_LINE_INCLUDED

// The width of the line round Kaya, Anahi and all they wear and carry (ToonOutlineTextured, TravelGearInk, BowMagic):
// one law, so skin, hair, cloth and steel are drawn by the same pen. Residents, creatures and scenery have their own.
//
// The width follows the size of the hero on the screen, whatever changes it: distance, lens or resolution. It has no
// smallest and no largest number of pixels: those made the line thicken against the figure as the camera left, and
// change its pace at two distances. It grows a little slower than the figure (the exponent): in true proportion a
// close-up would be drawn with a marker and a far hero would lose his line.
#define ZX_LINE_PLAY 0.162 // screen heights a metre takes at the game's own distance: 5.35 m through a 60 degree lens
#define ZX_LINE_PACE 0.6

// metres: width of the line at that distance. w: clip w of the point (1 for a camera without perspective). In pixels.
float ZxHeroLine(float metres, float w)
{
    float size = abs(UNITY_MATRIX_P[1][1]) * 0.5 / max(w, 0.05);
    return metres * ZX_LINE_PLAY * pow(size / ZX_LINE_PLAY, ZX_LINE_PACE) * _ScreenParams.y;
}

#endif
