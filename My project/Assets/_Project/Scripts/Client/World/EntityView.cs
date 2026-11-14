using Game.Client.World.Motion;
using Game.Shared.Core;
using UnityEngine;
using EntityId = Game.Shared.Core.EntityId;

namespace Game.Client.World
{
    /// <summary>
    /// Visual of one server entity. Interpolates between snapshots (simulation and presentation are separate, principle 9).
    /// The object itself sits at the middle of the figure and only turns around the vertical axis; the figure hangs
    /// under it, walks (limbs swing with the distance covered) and falls on its back when the entity dies.
    /// </summary>
    public sealed class EntityView : MonoBehaviour
    {
        private const float FallDegrees = -90f;
        private const float FallSeconds = 0.35f;

        private Vector3 _from;
        private Vector3 _to;
        private Quaternion _fromRotation;
        private Quaternion _toRotation;
        private float _t = 1f;
        private float _interval;
        private Figure _figure;
        private FigureMotion _motion;
        private HumanClipPlayer _clipPlayer;
        private Renderer[] _renderers;
        private Material[] _aliveMaterials;
        private Material _deadMaterial;
        private bool _isDead;
        private float _fall;
        private float _heightOffset;
        private Quaternion _modelFacing = Quaternion.identity;

        public EntityId Id { get; private set; }
        public Collider Collider { get; private set; }

        /// <summary>The look the figure was dressed from (players only): compared with the server's to see when to re-dress.</summary>
        public string[] Look { get; private set; }

        /// <summary>Width of the figure on the ground (for the target marker).</summary>
        public float Footprint => Mathf.Max(_figure.Size.x, _figure.Size.z);

        /// <summary>Height of the ground under the figure, relative to this object.</summary>
        public float GroundOffset => -_heightOffset;

        /// <summary>`modelYaw` turns the figure itself (degrees): for things whose direction the server does not send.</summary>
        public void Init(EntityId id, float interval, Figure figure, string[] look, Color deadColor, float modelYaw)
        {
            _modelFacing = Quaternion.Euler(0f, modelYaw, 0f);
            Id = id;
            _interval = interval;
            _deadMaterial = WorldPrimitives.Colored(deadColor);
            Collider = gameObject.AddComponent<BoxCollider>();
            SetFigure(figure, look);
        }

        /// <summary>
        /// Puts a figure on the entity, replacing the previous one (a player changed clothes). The entity keeps its
        /// place, its collider and its state; a motion clip that was playing ends.
        /// </summary>
        public void SetFigure(Figure figure, string[] look)
        {
            if (_figure != null)
            {
                // Destroy acts at the end of the frame: hide the old model now so the two are never seen together.
                _figure.Model.gameObject.SetActive(false);
                Destroy(_figure.Model.gameObject);
            }
            _figure = figure;
            Look = look;
            _heightOffset = figure.Size.y * 0.5f;
            figure.Model.SetParent(transform, false);
            ((BoxCollider)Collider).size = figure.Size;
            _renderers = figure.Model.GetComponentsInChildren<Renderer>();
            _aliveMaterials = new Material[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _aliveMaterials[i] = _renderers[i].sharedMaterial;
                if (_isDead)
                {
                    _renderers[i].sharedMaterial = _deadMaterial;
                }
            }
            _motion = new FigureMotion(figure);
            _clipPlayer = figure.Rig != null ? new HumanClipPlayer(figure.Rig) : null;
            PoseModel();
        }

        /// <summary>Stands the model up or lays it down according to how far the fall has gone.</summary>
        private void PoseModel()
        {
            _figure.Model.localRotation = _modelFacing * Quaternion.Euler(FallDegrees * _fall, 0f, 0f);
            _figure.Model.localPosition = new Vector3(0f, -_heightOffset + _figure.LieHeight * _fall, 0f);
        }

        /// <summary>Plays a motion clip (an emote) once; a step or death ends it. Figures without a skeleton ignore it.</summary>
        public void PlayClip(HumanClip clip)
        {
            if (_clipPlayer != null && clip != null && !_isDead)
            {
                _clipPlayer.Play(clip);
            }
        }

        public void SetInterval(float interval) => _interval = interval;

        public void Snap(Vec3 position, float yaw)
        {
            _to = ToWorld(position);
            _from = _to;
            _toRotation = Quaternion.Euler(0f, yaw, 0f);
            _fromRotation = _toRotation;
            _t = 1f;
            transform.SetPositionAndRotation(_to, _toRotation);
        }

        public void SetTarget(Vec3 position, float yaw, bool isDead)
        {
            _from = transform.position;
            _fromRotation = transform.rotation;
            _to = ToWorld(position);
            _toRotation = Quaternion.Euler(0f, yaw, 0f);
            _t = 0f;
            if (isDead != _isDead)
            {
                _isDead = isDead;
                for (int i = 0; i < _renderers.Length; i++)
                {
                    _renderers[i].sharedMaterial = isDead ? _deadMaterial : _aliveMaterials[i];
                }
            }
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            float moved = 0f;
            if (_t < 1f)
            {
                Vector3 before = transform.position;
                _t = _interval > 0f ? Mathf.Min(1f, _t + deltaTime / _interval) : 1f;
                Vector3 now = Vector3.Lerp(_from, _to, _t);
                transform.SetPositionAndRotation(now, Quaternion.Slerp(_fromRotation, _toRotation, _t));
                float dx = now.x - before.x;
                float dz = now.z - before.z;
                moved = Mathf.Sqrt(dx * dx + dz * dz);
            }
            float fallTarget = _isDead && _figure.FallsWhenDead ? 1f : 0f;
            if (_fall != fallTarget)
            {
                _fall = Mathf.MoveTowards(_fall, fallTarget, deltaTime / FallSeconds);
                PoseModel();
            }
            bool posed = _clipPlayer != null && _clipPlayer.IsPlaying;
            if (posed)
            {
                if (_isDead || FigureMotion.IsMoving(moved, deltaTime))
                {
                    _clipPlayer.Stop();
                }
                _clipPlayer.Tick(deltaTime, _figure.Model.rotation);
            }
            if (!_isDead)
            {
                _motion.Tick(moved, deltaTime, !posed);
            }
        }

        private Vector3 ToWorld(Vec3 position) => new Vector3(position.X, position.Y + _heightOffset, position.Z);
    }
}
