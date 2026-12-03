using UnityEngine;

namespace Storybook
{
    internal sealed class TrialRewardCrystal : MonoBehaviour
    {
        SpriteRenderer artwork;
        GameObject breakEffect;
        AudioClip breakSound;
        float range, baseHeight;
        bool broken;

        internal void Initialize(Sprite sprite, Material material, float interactionRange, GameObject effect, AudioClip sound)
        {
            range = interactionRange;
            breakEffect = effect;
            breakSound = sound;
            baseHeight = transform.localPosition.y;
            artwork = gameObject.AddComponent<SpriteRenderer>();
            artwork.sprite = sprite;
            artwork.sharedMaterial = material;
            artwork.sortingOrder = 1;
            artwork.spriteSortPoint = SpriteSortPoint.Pivot;
        }

        internal bool InRange(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            offset.y = 0f;
            return !broken && isActiveAndEnabled && offset.sqrMagnitude <= range * range;
        }

        void Update()
        {
            if (broken) return;
            Vector3 position = transform.localPosition;
            position.y = baseHeight + Mathf.Sin(Time.time * 2.65f) * .10f;
            transform.localPosition = position;
        }

        internal void Break()
        {
            if (broken) return;
            broken = true;
            artwork.enabled = false;
            if (breakSound != null) AudioSource.PlayClipAtPoint(breakSound, transform.position, .8f);
            if (breakEffect != null)
            {
                var effect = Instantiate(breakEffect, transform.position, Quaternion.identity, transform);
                effect.transform.localScale *= .43f;
                var particles = effect.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var system in particles)
                {
                    system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = system.main;
                    main.loop = false;
                    main.playOnAwake = false;
                    main.stopAction = ParticleSystemStopAction.None;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                foreach (var system in particles)
                    if (system.name is "Core" or "Stones" or "Flash") system.Play(false);
            }
            Destroy(gameObject, .55f);
        }
    }
}