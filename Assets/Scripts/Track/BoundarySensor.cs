using System;
using UnityEngine;

namespace AhmedabadRTO
{
    public enum BoundarySensorKind
    {
        Curb,
        YellowLine,
        SensorPole,
        ParkingBoundary,
        WallObstacle
    }

    public class BoundarySensor : MonoBehaviour
    {
        public BoundarySensorKind sensorKind = BoundarySensorKind.Curb;
        public TestStageId stageId;
        public string label = "Track Boundary";
        public bool isTriggerLine = false;

        public event Action<BoundarySensor, VehicleController, Vector3> OnSensorTriggered;

        private float _lastTriggerTime = -10f;
        private Renderer _renderer;
        private Color _flashUntilColor = Color.red;
        private float _flashEndTime;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _mpb = new MaterialPropertyBlock();
            var col = GetComponent<Collider>();
            if (col != null && isTriggerLine)
                col.isTrigger = true;
        }

        private void Update()
        {
            if (_renderer == null || _flashEndTime <= 0f) return;
            if (Time.time >= _flashEndTime)
            {
                _flashEndTime = 0f;
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                _renderer.GetPropertyBlock(_mpb);
                _mpb.SetColor("_EmissionColor", Color.black);
                _renderer.SetPropertyBlock(_mpb);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isTriggerLine) return;
            TryFire(other.GetComponentInParent<VehicleController>(), other.ClosestPoint(transform.position));
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isTriggerLine) return;
            Vector3 pt = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            TryFire(collision.collider.GetComponentInParent<VehicleController>(), pt);
        }

        private void TryFire(VehicleController vehicle, Vector3 contactPoint)
        {
            if (vehicle == null) return;
            if (Time.time - _lastTriggerTime < 0.85f) return;
            _lastTriggerTime = Time.time;

            FlashWarning();
            OnSensorTriggered?.Invoke(this, vehicle, contactPoint);
        }

        private void FlashWarning()
        {
            if (_renderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetColor("_EmissionColor", _flashUntilColor * 2.5f);
            _renderer.SetPropertyBlock(_mpb);
            _flashEndTime = Time.time + 0.55f;
        }
    }
}
