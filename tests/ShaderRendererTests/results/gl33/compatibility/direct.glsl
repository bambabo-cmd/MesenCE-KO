#if defined(VERTEX)
in vec4 VertexCoord; in vec2 TexCoord; uniform mat4 MVPMatrix; out vec2 uv; void main(){gl_Position=MVPMatrix*VertexCoord;uv=TexCoord;}
#else
in vec2 uv; out vec4 FragColor; uniform sampler2D Texture;

void main(){FragColor=vec4(texture(Texture,uv).rgb,1.0);}
#endif
