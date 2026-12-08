using Silk.NET.Maths;
using Silk.NET.OpenGL;
using System.Globalization;

namespace Szeminarium1_24_02_17_2
{
    internal class ObjResourceReader
    {
        public static unsafe GlObject CreateTeapotWithColor(GL Gl, float[] faceColor)
        {
            return CreateObjWithColor(Gl, faceColor, "Szeminarium1_24_02_17_2.Resources.teapot.obj");
        }

        public static unsafe GlObject CreateObjWithColor(GL Gl, float[] faceColor, string resourceName)
        {
            uint vao = Gl.GenVertexArray();
            Gl.BindVertexArray(vao);

            ReadObjData(resourceName, out var objVertices, out var objNormals, out var objFaces);

            List<float> glVertices = new List<float>();
            List<float> glColors = new List<float>();
            List<uint> glIndices = new List<uint>();

            CreateGlArraysFromObjArrays(faceColor, objVertices, objNormals, objFaces, glVertices, glColors, glIndices);

            return CreateOpenGlObject(Gl, vao, glVertices, glColors, glIndices);
        }

        private static unsafe GlObject CreateOpenGlObject(GL Gl, uint vao, List<float> glVertices, List<float> glColors, List<uint> glIndices)
        {
            uint offsetPos = 0;
            uint offsetNormal = offsetPos + (3 * sizeof(float));
            uint vertexSize = offsetNormal + (3 * sizeof(float));

            uint vertices = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ArrayBuffer, vertices);
            Gl.BufferData(GLEnum.ArrayBuffer, (ReadOnlySpan<float>)glVertices.ToArray().AsSpan(), GLEnum.StaticDraw);
            Gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, vertexSize, (void*)offsetPos);
            Gl.EnableVertexAttribArray(0);

            Gl.EnableVertexAttribArray(2);
            Gl.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, vertexSize, (void*)offsetNormal);

            uint colors = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ArrayBuffer, colors);
            Gl.BufferData(GLEnum.ArrayBuffer, (ReadOnlySpan<float>)glColors.ToArray().AsSpan(), GLEnum.StaticDraw);
            Gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, 0, null);
            Gl.EnableVertexAttribArray(1);

            uint indices = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ElementArrayBuffer, indices);
            Gl.BufferData(GLEnum.ElementArrayBuffer, (ReadOnlySpan<uint>)glIndices.ToArray().AsSpan(), GLEnum.StaticDraw);

            // release array buffer
            Gl.BindBuffer(GLEnum.ArrayBuffer, 0);
            uint indexArrayLength = (uint)glIndices.Count;

            return new GlObject(vao, vertices, colors, indices, indexArrayLength, Gl);
        }

        private static unsafe void CreateGlArraysFromObjArrays(
            float[] faceColor,
            List<float[]> objVertices,
            List<float[]> objNormals,
            List<(int VertexIndex, int? NormalIndex)[]> objFaces,
            List<float> glVertices,
            List<float> glColors,
            List<uint> glIndices)
        {
            Dictionary<string, int> glVertexIndices = new Dictionary<string, int>();

            foreach (var objFace in objFaces)
            {
                // Alapértelmezett (szemináriumi) normális számítása arra az esetre, ha nincs vn megadva
                Vector3D<float> fallbackNormal = Vector3D<float>.Zero;
                bool hasExplicitNormals = objFace.All(v => v.NormalIndex.HasValue);

                if (!hasExplicitNormals)
                {
                    var aObjVertex = objVertices[objFace[0].VertexIndex];
                    var a = new Vector3D<float>(aObjVertex[0], aObjVertex[1], aObjVertex[2]);
                    var bObjVertex = objVertices[objFace[1].VertexIndex];
                    var b = new Vector3D<float>(bObjVertex[0], bObjVertex[1], bObjVertex[2]);
                    var cObjVertex = objVertices[objFace[2].VertexIndex];
                    var c = new Vector3D<float>(cObjVertex[0], cObjVertex[1], cObjVertex[2]);

                    fallbackNormal = Vector3D.Normalize(Vector3D.Cross(b - a, c - a));
                }

                // 3 csúcspont feldolgozása
                for (int i = 0; i < objFace.Length; ++i)
                {
                    var objVertex = objVertices[objFace[i].VertexIndex];

                    Vector3D<float> normal;
                    if (objFace[i].NormalIndex.HasValue)
                    {
                        var n = objNormals[objFace[i].NormalIndex.Value];
                        normal = Vector3D.Normalize(new Vector3D<float>(n[0], n[1], n[2]));
                    }
                    else
                    {
                        normal = fallbackNormal;
                    }

                    // create gl description of vertex
                    List<float> glVertex = new List<float>();
                    glVertex.AddRange(objVertex);
                    glVertex.Add(normal.X);
                    glVertex.Add(normal.Y);
                    glVertex.Add(normal.Z);

                    // check if vertex exists
                    var glVertexStringKey = string.Join(" ", glVertex);
                    if (!glVertexIndices.ContainsKey(glVertexStringKey))
                    {
                        glVertices.AddRange(glVertex);
                        glColors.AddRange(faceColor);
                        glVertexIndices.Add(glVertexStringKey, glVertexIndices.Count);
                    }

                    // add vertex to triangle indices
                    glIndices.Add((uint)glVertexIndices[glVertexStringKey]);
                }
            }
        }

        private static void ReadObjData(
            string resourceName,
            out List<float[]> objVertices,
            out List<float[]> objNormals,
            out List<(int VertexIndex, int? NormalIndex)[]> objFaces)
        {
            objVertices = new List<float[]>();
            objNormals = new List<float[]>();
            objFaces = new List<(int VertexIndex, int? NormalIndex)[]>();

            using Stream objStream = typeof(ObjResourceReader).Assembly.GetManifestResourceStream(resourceName)
                ?? throw new FileNotFoundException($"Az erőforrás nem található: {resourceName}");
            using StreamReader objReader = new StreamReader(objStream);

            while (!objReader.EndOfStream)
            {
                var line = objReader.ReadLine()?.Trim();

                if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
                    continue;

                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2)
                    continue;

                var lineClassifier = parts[0];

                switch (lineClassifier)
                {
                    case "v":
                        float[] vertex = new float[3];
                        for (int i = 0; i < 3; ++i)
                            vertex[i] = float.Parse(parts[i + 1], CultureInfo.InvariantCulture);
                        objVertices.Add(vertex);
                        break;

                    case "vn":
                        float[] normal = new float[3];
                        for (int i = 0; i < 3; ++i)
                            normal[i] = float.Parse(parts[i + 1], CultureInfo.InvariantCulture);
                        objNormals.Add(normal);
                        break;

                    case "f":
                        var faceVertices = new (int VertexIndex, int? NormalIndex)[parts.Length - 1];
                        for (int i = 0; i < faceVertices.Length; ++i)
                        {
                            var indices = parts[i + 1].Split('/');

                            // Csúcspont index (1-alapú vagy negatív -> 0-alapú)
                            int rawV = int.Parse(indices[0], CultureInfo.InvariantCulture);
                            int vIdx = rawV < 0 ? objVertices.Count + rawV : rawV - 1;

                            // Normális index (ha van 3. elem és nem üres)
                            int? vnIdx = null;
                            if (indices.Length >= 3 && !string.IsNullOrEmpty(indices[2]))
                            {
                                int rawVn = int.Parse(indices[2], CultureInfo.InvariantCulture);
                                vnIdx = rawVn < 0 ? objNormals.Count + rawVn : rawVn - 1;
                            }

                            faceVertices[i] = (vIdx, vnIdx);
                        }

                        // Háromszögelés (triangle fan), ha a lapnak 3-nál több csúcsa van (pl. négyszög)
                        for (int i = 1; i < faceVertices.Length - 1; ++i)
                        {
                            objFaces.Add(new[] { faceVertices[0], faceVertices[i], faceVertices[i + 1] });
                        }
                        break;
                }
            }
        }
    }
}