#if defined(VERTEX)
in vec4 VertexCoord; in vec2 TexCoord; uniform mat4 MVPMatrix; out vec2 uv; void main(){gl_Position=MVPMatrix*VertexCoord;uv=TexCoord;}
#else
in vec2 uv; out vec4 FragColor; uniform sampler2D Texture;
uniform sampler2D ColorLUT;
void main(){FragColor=vec4(textureLod(ColorLUT,vec2(0.5),1.0).rgb,1.0);}
#endif
