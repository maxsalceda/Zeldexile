using UnityEngine;

namespace Zeldexile.Characters
{
    /// <summary>
    /// What a staff does while its clip plays, frame by frame, written beside the clip by Tools/Cajado/caj_lanca.py: where its
    /// head points in the hero's own space, and how far the left hand is on the shaft. The bones alone do not say it: the shaft
    /// lies across the palm where a wrist would bend too far.
    /// </summary>
    internal sealed class StaffLine
    {
        [System.Serializable]
        private sealed class Data
        {
            public int quadros;
            public float bate, esquerda;
            public float[] linha, puxa;
        }

        private Data _data;

        /// <summary>Seconds into the clip when the head stops on its mark: where a spell would leave it.</summary>
        internal float Strike => _data.bate;
        /// <summary>Metres from the right hand down the shaft to the left one.</summary>
        internal float Below => _data.esquerda;

        internal static StaffLine Load(string clip)
        {
            var asset = Resources.Load<TextAsset>("Models/Skinned/" + DirectClip.Folder + "/" + clip + "_haste");
            var data = asset != null ? JsonUtility.FromJson<Data>(asset.text) : null;
            if (data?.linha == null || data.puxa == null || data.quadros <= 0 || data.puxa.Length < 2 || data.linha.Length != data.puxa.Length * 3) return null;
            return new StaffLine { _data = data };
        }

        internal Vector3 At(float time)
        {
            var i = Frame(time, out var part);
            return Vector3.Slerp(Way(i), Way(i + 1), part);
        }

        internal float Pull(float time)
        {
            var i = Frame(time, out var part);
            return Mathf.Lerp(_data.puxa[i], _data.puxa[i + 1], part);
        }

        private Vector3 Way(int i) => new Vector3(_data.linha[i * 3], _data.linha[i * 3 + 1], _data.linha[i * 3 + 2]);

        private int Frame(float time, out float part)
        {
            var at = Mathf.Clamp(time * _data.quadros, 0f, _data.puxa.Length - 1.001f);
            var i = (int)at;
            part = at - i;
            return i;
        }
    }
}
