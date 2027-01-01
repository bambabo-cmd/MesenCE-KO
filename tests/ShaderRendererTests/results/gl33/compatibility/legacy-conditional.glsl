#if defined(VERTEX)
#if __VERSION__ >= 130
#define ATTR in
#define VARY out
#else
#define ATTR attribute
#define VARY varying
#endif
ATTR vec4 VertexCoord;ATTR vec4 TexCoord;VARY vec2 uv;uniform mat4 MVPMatrix;void main(){gl_Position=MVPMatrix*VertexCoord;uv=TexCoord.xy;}
#elif defined(FRAGMENT)
#if __VERSION__ >= 130
#define VARY in
#define TEX texture
out vec4 FragColor;
#else
#define VARY varying
#define TEX texture2D
#define FragColor gl_FragColor
#endif
VARY vec2 uv;uniform sampler2D Texture;void main(){FragColor=TEX(Texture,uv);}
#endif
