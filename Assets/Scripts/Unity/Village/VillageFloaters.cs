using System.Collections.Generic;
using UnityEngine;

namespace DBV.Unity
{
    /// <summary>
    /// 마을의 떠오르는 결과 글자 (docs/specs/_archive/village-feedback.md §4.4). 월드 좌표에서 글자를 만들어 위로 올라가며 사라지고 파괴한다.
    /// 규칙은 없다. 무엇을 띄울지는 호출한 쪽이 정한다. 시간은 호출한 쪽이 넘기므로(Time.unscaledTime) 시험에서 흘릴 수 있다.
    /// </summary>
    public sealed class VillageFloaters
    {
        public const float FloatSeconds = 1.5f;     // [임시]
        public const float FloatRise = 2.5f;        // [임시]
        public const int MaxCount = 8;              // [임시] 넘으면 가장 오래된 것을 지운다.
        private const float TextScale = 3f;         // [임시] 카메라가 멀어 이름표처럼 키운다.

        private sealed class Floater
        {
            public GameObject Object;
            public TextMesh Text;
            public Vector3 Start;
            public float Born;
            public float Life;
            public Color Color;
        }

        private readonly Transform _root;
        private readonly List<Floater> _items = new List<Floater>();
        private readonly float _seconds;
        private readonly float _rise;
        private readonly float _scale;
        private readonly bool _villageRotation;

        public VillageFloaters(Transform root)
            : this(root, FloatSeconds, FloatRise, TextScale)
        {
            _villageRotation = true;
        }

        /// <summary>다른 화면용(던전의 피해 숫자). 글자는 지금 시점의 카메라를 향한다(WorldLabels).</summary>
        public VillageFloaters(Transform root, float seconds, float rise, float scale)
        {
            _root = root;
            _seconds = seconds;
            _rise = rise;
            _scale = scale;
        }

        /// <summary>모두 지운다.</summary>
        public void Clear()
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                Remove(i);
            }
        }

        public int Count
        {
            get { return _items.Count; }
        }

        /// <summary>i번째(가장 오래된 것이 0) 글자의 문구.</summary>
        public string TextAt(int index)
        {
            return _items[index].Text.text;
        }

        /// <summary>월드 위치 world에서 시작하는 글자를 띄운다. lifeScale 배로 오래 보인다. 최대 개수를 넘으면 가장 오래된 것을 먼저 지운다.</summary>
        public void Spawn(Vector3 world, string text, Color color, float now, float lifeScale = 1f)
        {
            while (_items.Count >= MaxCount)
            {
                Remove(0);
            }

            GameObject go = WorldLabels.Make(_root, text, false, world, 0f);
            if (_villageRotation)
            {
                go.transform.rotation = Quaternion.Euler(VillageView.PitchDegrees, 0f, 0f);
            }

            go.transform.localScale = Vector3.one * _scale;
            TextMesh tm = go.GetComponent<TextMesh>();
            tm.color = color;
            _items.Add(new Floater
            {
                Object = go,
                Text = tm,
                Start = go.transform.localPosition,
                Born = now,
                Life = _seconds * lifeScale,
                Color = color
            });
        }

        /// <summary>올라가고 흐려지게 하고, 수명이 다한 것을 지운다. 매 프레임 부른다.</summary>
        public void Tick(float now)
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                Floater f = _items[i];
                float t = (now - f.Born) / f.Life;
                if (t >= 1f)
                {
                    Remove(i);
                    continue;
                }

                if (t < 0f)
                {
                    t = 0f;
                }

                f.Object.transform.localPosition = f.Start + new Vector3(0f, _rise * t, 0f);
                Color c = f.Color;
                c.a = f.Color.a * (1f - t * t);
                f.Text.color = c;
            }
        }

        private void Remove(int index)
        {
            Floater f = _items[index];
            _items.RemoveAt(index);
            f.Object.transform.SetParent(null, false);
            ViewObjects.Dispose(f.Object);
        }
    }
}
