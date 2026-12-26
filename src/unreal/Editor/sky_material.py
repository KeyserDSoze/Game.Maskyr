"""Clouds, stars and a moon laid over Unreal's own sky (#350).

A see-through dome far above the city. The atmosphere behind it keeps drawing the blue, the
sunsets and the sun's disc; the dome adds what the atmosphere has not. The game sets the values
as the day goes by.
"""
import unreal

NAME="M_MaskyrSky"
FOLDER="/Game/Generated/Materials"
# The defaults are a plain afternoon.
VECTORS={"SunDir":(.5,-.5,.7),"MoonDir":(-.45,.55,.7),"CloudLit":(3.0,2.85,2.65),"CloudShade":(1.25,1.3,1.5)}
SCALARS={"Night":0.,"MoonShow":0.,"Cloudiness":.42}
# The body of a Custom node. V points from the pixel to the eye. It returns the light added and,
# in alpha, how much of the sky behind is covered.
SKY="""float3 d = normalize(-V);
float up = d.z;
float3 color = Night * lerp(float3(0.016, 0.021, 0.040), float3(0.003, 0.006, 0.018), saturate(up * 2.5));
float alpha = 0.0;

float3 p = d * 190.0;
float3 cell = floor(p);
float h = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
float3 jitter = frac(h * float3(11.3, 17.7, 23.9)) - 0.5;
float away = length(p - (cell + 0.5 + jitter * 0.5));
float twinkle = 0.8 + 0.2 * sin(Time * 2.7 + h * 97.0);
float star = step(0.982, h) * saturate(1.0 - away / 0.34) * (0.35 + 1.3 * frac(h * 57.31)) * twinkle;
color += float3(0.85, 0.9, 1.0) * star * saturate(Night * 1.6 - 0.35) * saturate(up * 8.0);

float toMoon = dot(d, MoonDir);
float disc = smoothstep(0.99975, 0.99982, toMoon);
float3 face = floor((d - MoonDir * toMoon) * 700.0);
float seas = frac(sin(dot(face, float3(12.9898, 78.233, 37.719))) * 43758.5453);
color += float3(1.25, 1.3, 1.45) * disc * (0.78 + 0.22 * seas) * MoonShow;
color += float3(0.05, 0.06, 0.09) * pow(saturate(toMoon), 700.0) * MoonShow;

if (up > 0.01)
{
    float2 q = d.xy / (up + 0.14) * 1.35 + Time * float2(0.0045, 0.0017);
    float n = 0.0;
    float a = 0.55;
    for (int i = 0; i < 5; ++i)
    {
        float2 c = floor(q);
        float2 f = frac(q);
        f = f * f * (3.0 - 2.0 * f);
        float4 k = float4(dot(c, float2(127.1, 311.7)), dot(c + float2(1.0, 0.0), float2(127.1, 311.7)),
            dot(c + float2(0.0, 1.0), float2(127.1, 311.7)), dot(c + float2(1.0, 1.0), float2(127.1, 311.7)));
        k = frac(sin(k) * 43758.5453);
        n += a * lerp(lerp(k.x, k.y, f.x), lerp(k.z, k.w, f.x), f.y);
        q = q * 2.07 + float2(17.1, 9.2);
        a *= 0.5;
    }
    float edge = 1.02 - Cloudiness;
    float cover = smoothstep(edge, edge + 0.28, n) * saturate((up - 0.01) * 6.0) * 0.92;
    float thick = saturate((n - edge) * 2.4);
    float3 cloud = lerp(CloudLit, CloudShade, thick * 0.85);
    cloud += CloudLit * pow(saturate(dot(d, SunDir)), 14.0) * (1.0 - thick) * 0.7;
    color = color * (1.0 - cover) + cloud * cover;
    alpha = cover;
}
return float4(color, alpha);"""

def ensure():
    assets=unreal.get_editor_subsystem(unreal.EditorAssetSubsystem)
    tools=unreal.AssetToolsHelpers.get_asset_tools()
    edit=unreal.MaterialEditingLibrary
    path=FOLDER+"/"+NAME
    if assets.does_asset_exist(path):return unreal.load_asset(path)
    material=tools.create_asset(NAME,FOLDER,unreal.Material,unreal.MaterialFactoryNew())
    if not material:raise RuntimeError("Sky material creation failed")
    material.set_editor_property("blend_mode",unreal.BlendMode.BLEND_ALPHA_COMPOSITE)
    material.set_editor_property("shading_model",unreal.MaterialShadingModel.MSM_UNLIT)
    material.set_editor_property("two_sided",True)
    # The dome is the sky itself: the city's haze must not lie over it.
    material.set_editor_property("use_translucency_vertex_fog",False)

    def node(cls,x,y):
        result=edit.create_material_expression(material,cls,x,y)
        if not result:raise RuntimeError("Sky expression failed")
        return result
    def connect(a,out,b,into):
        if not edit.connect_material_expressions(a,out,b,into):raise RuntimeError("Sky connection failed "+into)
    def output(n,prop):
        if not edit.connect_material_property(n,"",prop):raise RuntimeError("Sky output failed")

    sources=[("V",node(unreal.MaterialExpressionCameraVectorWS,-900,0),""),
             ("Time",node(unreal.MaterialExpressionTime,-900,120),"")]
    y=240
    for label,value in VECTORS.items():
        n=node(unreal.MaterialExpressionVectorParameter,-900,y);y+=180
        n.set_editor_property("parameter_name",label)
        n.set_editor_property("default_value",unreal.LinearColor(value[0],value[1],value[2],1))
        sources.append((label,n,"RGB"))
    for label,value in SCALARS.items():
        n=node(unreal.MaterialExpressionScalarParameter,-900,y);y+=100
        n.set_editor_property("parameter_name",label);n.set_editor_property("default_value",value)
        sources.append((label,n,""))
    sky=node(unreal.MaterialExpressionCustom,-500,0)
    inputs=[]
    for label,_,_ in sources:
        item=unreal.CustomInput();item.set_editor_property("input_name",label);inputs.append(item)
    sky.set_editor_property("description","MaskyrSky")
    sky.set_editor_property("output_type",unreal.CustomMaterialOutputType.CMOT_FLOAT4)
    sky.set_editor_property("inputs",inputs)
    sky.set_editor_property("code",SKY)
    for label,source,out in sources:connect(source,out,sky,label)
    for keep,prop,y in ((("r","g","b"),unreal.MaterialProperty.MP_EMISSIVE_COLOR,0),
                        (("a",),unreal.MaterialProperty.MP_OPACITY,200)):
        mask=node(unreal.MaterialExpressionComponentMask,-200,y)
        for channel in "rgba":mask.set_editor_property(channel,channel in keep)
        connect(sky,"",mask,"")
        output(mask,prop)
    edit.recompile_material(material)
    edit.get_statistics(material)  # Waits for the shader compiler, so a failure reaches the log.
    if not assets.save_loaded_asset(material,only_if_is_dirty=False):raise RuntimeError("Sky material save failed")
    return material
