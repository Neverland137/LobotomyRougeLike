using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    // TextGenerator emits one quad per UTF-16 character, including line breaks.
    public sealed class AnnouncementLinkColor : BaseMeshEffect
    {
        public int start;
        public int length;
        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive() || length <= 0) return;
            int first = Mathf.Clamp(start * 4, 0, vertices.currentVertCount);
            int last = Mathf.Clamp((start + length) * 4, first, vertices.currentVertCount);
            for (int i = first; i < last; i++)
            {
                UIVertex vertex = new UIVertex();
                vertices.PopulateUIVertex(ref vertex, i);
                vertex.color = new Color32(255, 209, 64, vertex.color.a);
                vertices.SetUIVertex(vertex, i);
            }
        }
    }
}
