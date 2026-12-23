// Tira do jogo as poses da camisa que a55_panos.py usa. NÃO faz parte do jogo: cole em uma CÓPIA do projeto, nunca nesta pasta.
//  1. No fim de Scripts/Runtime/Gameplay/HairCapture.cs, dentro do namespace, cole a classe abaixo.
//  2. Em HairCapture.Clothes(), chame antes de tudo:  if (Frames % 18 == 1) ShirtPoses.Write(rig);
//  3. Gere o build da cópia e rode, com ZX_PANO apontando para cada arquivo de Builds/anahi/panos:
//       pano1.bin  -zxheroi anahi -zxcabelo -zxparte planar,nadar,pulo,escalar
//       pano2.bin  -zxheroi anahi -zxcabelo -zxparte golpes,correr,andar,agachar,rolar
//       pano3.bin  -zxheroi anahi -zxcabelo -zxparte planar      (sozinho: na lista de cima o planador não chegou a abrir)
//       pano4.bin  -zxheroi anahi -zxcabelo -zxparte escalar
// Formato (little-endian): vértices, índices, ossos; nomes; posição e normal de repouso; ossos e pesos; triângulos; bind poses;
// depois, por pose, a matriz de cada osso e a posição de cada vértice (ossos e formas corretivas), no espaço da raiz do herói.
internal static class ShirtPoses
{
    private static BinaryWriter _w;

    internal static void Write(KayaRig rig)
    {
        var skin = rig.Renderer("camisa_de_linho");
        var mesh = skin.sharedMesh;
        void V(Vector3 x) { _w.Write(x.x); _w.Write(x.y); _w.Write(x.z); }
        void M(Matrix4x4 m) { for (var i = 0; i < 16; i++) _w.Write(m[i]); }
        if (_w == null)
        {
            _w = new BinaryWriter(File.Create(Environment.GetEnvironmentVariable("ZX_PANO")));
            _w.Write(mesh.vertexCount); _w.Write(mesh.triangles.Length); _w.Write(skin.bones.Length);
            foreach (var bone in skin.bones) _w.Write(bone.name);
            foreach (var x in mesh.vertices) V(x);
            foreach (var x in mesh.normals) V(x);
            foreach (var x in mesh.boneWeights)
            {
                _w.Write(x.boneIndex0); _w.Write(x.boneIndex1); _w.Write(x.boneIndex2); _w.Write(x.boneIndex3);
                _w.Write(x.weight0); _w.Write(x.weight1); _w.Write(x.weight2); _w.Write(x.weight3);
            }
            foreach (var x in mesh.triangles) _w.Write(x);
            foreach (var m in mesh.bindposes) M(m);
        }

        var still = rig.transform.worldToLocalMatrix;
        foreach (var bone in skin.bones) M(still * bone.localToWorldMatrix);
        var baked = new Mesh();
        skin.BakeMesh(baked, true);
        var to = still * skin.transform.localToWorldMatrix;
        foreach (var x in baked.vertices) V(to.MultiplyPoint3x4(x));
        UnityEngine.Object.Destroy(baked);
        _w.Flush();
    }
}
