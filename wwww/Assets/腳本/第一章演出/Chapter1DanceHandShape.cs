using UnityEngine;

// The seven wedding body meshes have rigid hands without finger bones. Each entry
// identifies a palmar knuckle vertex on both the relaxed and curled surface in wrist space.
internal readonly struct Chapter1DanceHandShape
{
    internal readonly Vector3 contact, relaxedContact;
    internal readonly Quaternion frame;
    readonly string mesh;
    readonly int wrist;
    internal readonly int vertex;

    Chapter1DanceHandShape(string mesh, int wrist, int vertex, Vector3 fingers, Vector3 normal,
        Vector3 contact, Vector3 relaxedContact)
    {
        this.mesh = mesh;
        this.wrist = wrist;
        this.vertex = vertex;
        this.contact = contact;
        this.relaxedContact = relaxedContact;
        frame = Quaternion.LookRotation(fingers, normal);
    }

    static readonly Chapter1DanceHandShape[] shapes =
    {
        new Chapter1DanceHandShape("tripo_node_33432f6c", 38, 237,
            new Vector3(0.015747824f, 0.86932835f, -0.49398404f), new Vector3(0.99890834f, -0.035408747f, -0.030468917f),
            new Vector3(0.010353881f, 0.057147721f, -0.042850055f), new Vector3(0.0060411028f, 0.058057332f, -0.043147816f)),
        new Chapter1DanceHandShape("tripo_node_33432f6c", 28, 16362,
            new Vector3(-0.020855046f, 0.79836644f, -0.60181069f), new Vector3(-0.9986878f, -0.044796328f, -0.02481875f),
            new Vector3(-0.009182324f, 0.051476808f, -0.046223473f), new Vector3(-0.0056934657f, 0.052185247f, -0.046551984f)),
        new Chapter1DanceHandShape("tripo_node_3a511942", 40, 168,
            new Vector3(-0.082789552f, 0.99509127f, 0.054214911f), new Vector3(0.96664487f, 0.093415649f, -0.23847685f),
            new Vector3(-0.00056968789f, 0.079018991f, 0.0039347607f), new Vector3(-0.0050724908f, 0.079403162f, 0.0050732277f)),
        new Chapter1DanceHandShape("tripo_node_3a511942", 30, 19799,
            new Vector3(0.014499521f, 0.99842245f, -0.054243582f), new Vector3(-0.97352168f, 0.0017188553f, -0.22858822f),
            new Vector3(-0.0061855513f, 0.074394768f, -0.015081648f), new Vector3(0.00030341644f, 0.075896827f, -0.01364539f)),
        new Chapter1DanceHandShape("tripo_node_4931ae9c", 40, 315,
            new Vector3(-0.13789156f, 0.99022618f, 0.020929147f), new Vector3(0.98598945f, 0.13523761f, 0.097650401f),
            new Vector3(-0.0015665986f, 0.075796817f, -0.0015727829f), new Vector3(-0.0055041549f, 0.075913049f, -0.0019402573f)),
        new Chapter1DanceHandShape("tripo_node_4931ae9c", 30, 18750,
            new Vector3(0.10238365f, 0.99445762f, -0.023908996f), new Vector3(-0.99261587f, 0.10370665f, 0.062917948f),
            new Vector3(-0.0017501971f, 0.060051627f, -0.006829146f), new Vector3(0.00151284f, 0.060265147f, -0.0070455852f)),
        new Chapter1DanceHandShape("tripo_node_55823c37", 38, 838,
            new Vector3(0.24947477f, 0.96249417f, 0.10661758f), new Vector3(0.7823138f, -0.13542502f, -0.60798452f),
            new Vector3(0.010417071f, 0.053749778f, 0.0035219242f), new Vector3(0.0097661081f, 0.053936337f, 0.0040499008f)),
        new Chapter1DanceHandShape("tripo_node_55823c37", 28, 19456,
            new Vector3(-0.33868881f, 0.94079009f, 0.01427918f), new Vector3(-0.91369258f, -0.33248084f, 0.23371425f),
            new Vector3(-0.014671703f, 0.055186833f, 0.0041588824f), new Vector3(-0.013363574f, 0.055843726f, 0.003811975f)),
        new Chapter1DanceHandShape("tripo_node_a195338d", 38, 675,
            new Vector3(-0.073600567f, 0.98591998f, -0.15014907f), new Vector3(0.69436117f, 0.15873033f, 0.70190259f),
            new Vector3(-0.0067105276f, 0.071558629f, -0.0035627916f), new Vector3(-0.0083628564f, 0.07148374f, -0.0052559427f)),
        new Chapter1DanceHandShape("tripo_node_a195338d", 28, 19186,
            new Vector3(0.10605074f, 0.99421095f, -0.017257845f), new Vector3(-0.61631005f, 0.079340955f, 0.78349661f),
            new Vector3(0.0011740701f, 0.076417546f, 0.0047126843f), new Vector3(0.0036504889f, 0.076751445f, 0.0016406207f)),
        new Chapter1DanceHandShape("tripo_node_e2dbffa6", 40, 171,
            new Vector3(-0.1813737f, 0.98311514f, 0.024252656f), new Vector3(0.9502779f, 0.1688611f, 0.26164448f),
            new Vector3(-0.010032991f, 0.07938988f, 0.0027152257f), new Vector3(-0.015524381f, 0.079532437f, 0.0012849737f)),
        new Chapter1DanceHandShape("tripo_node_e2dbffa6", 30, 18676,
            new Vector3(0.0072674993f, 0.98932086f, 0.14557273f), new Vector3(-0.99513931f, -0.0071419862f, 0.09821785f),
            new Vector3(-0.0036804557f, 0.070261707f, 0.012087714f), new Vector3(0.0016705486f, 0.071400652f, 0.011722328f)),
        new Chapter1DanceHandShape("tripo_node_f32c0c9b", 40, 85,
            new Vector3(-0.10490405f, 0.99298911f, 0.054477218f), new Vector3(0.97390932f, 0.11366432f, -0.1964206f),
            new Vector3(-0.00086650841f, 0.080866906f, -0.00078674231f), new Vector3(-0.0072937678f, 0.081511674f, 0.00055575997f)),
        new Chapter1DanceHandShape("tripo_node_f32c0c9b", 30, 20363,
            new Vector3(0.023384084f, 0.99921067f, -0.032112509f), new Vector3(-0.97606503f, 0.015871767f, -0.21689893f),
            new Vector3(-0.00068566014f, 0.066293248f, -0.011821384f), new Vector3(0.0010694314f, 0.066471437f, -0.011439088f)),
    };

    internal static bool TryGet(string mesh, int wrist, out Chapter1DanceHandShape shape)
    {
        foreach (var entry in shapes)
            if (entry.mesh == mesh && entry.wrist == wrist)
            {
                shape = entry;
                return true;
            }
        shape = default;
        return false;
    }
}
