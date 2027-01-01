#pragma parameter AMOUNT "Amount" 1.0 0.0 1.0 0.05
#include "util.inc"
#if defined(VERTEX)
in vec4 VertexCoord; in vec2 TexCoord; uniform mat4 MVPMatrix; out vec2 uv; void main(){gl_Position=MVPMatrix*VertexCoord;uv=TexCoord;}
#else
in vec2 uv; out vec4 FragColor; uniform sampler2D Texture;
uniform sampler2D ColorLUT;uniform float AMOUNT;
void main(){FragColor=vec4(identityColor(texture(ColorLUT,vec2(0.25,0.25)).rgb)*AMOUNT,1.0);}
#endif
