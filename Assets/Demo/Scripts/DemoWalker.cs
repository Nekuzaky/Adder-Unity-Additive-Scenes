using UnityEngine;

namespace Nekuzaky.Strata.Demo
{
    /// <summary>Walks the player back and forth along the road so the chunks stream in and out.</summary>
    public sealed class DemoWalker : MonoBehaviour
    {
        #region Public

        [Header("Path")]
        public float m_start = -10f;
        public float m_end = 170f;

        [Space(10), Header("Motion")]
        public float m_speed = 12f;

        #endregion


        #region Private and Protected

        private float _direction = 1f;

        #endregion


        #region Unity API

        private void Update()
        {
            var position = transform.position;
            position.x += _direction * m_speed * Time.deltaTime;
            if (position.x > m_end || position.x < m_start) _direction = -_direction;
            position.x = Mathf.Clamp(position.x, m_start, m_end);
            transform.position = position;
        }

        #endregion
    }
}
