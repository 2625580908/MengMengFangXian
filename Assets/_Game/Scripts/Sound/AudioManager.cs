using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.Linq;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    public Sound[] musicSounds, sfxSounds;
    private AudioSource musicSource, sfxSource;

    public Dictionary<int, AudioSource> sfxSources = new Dictionary<int, AudioSource>();
    public event Action<string> SfxPlayed;
    bool sfxPaused;
    float nextEnemyHit;

    private void Awake()
    {
        if(Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }
    private void Start()
    {
        musicSource = GameObject.Find("MusicSource").GetComponent<AudioSource>();
        sfxSource = GameObject.Find("SFXSource").GetComponent<AudioSource>();
        PlayMusic();
        GameEvents.Instance.OnMenuDisplay += SFXPause;
    }

    private void OnDisable()
    {
        GameEvents.Instance.OnMenuDisplay -= SFXPause;
    }

    public void PlayMusic()
    {
        if(musicSounds.Length > 0)
        {
            StartCoroutine(PlayOneMusic());
        }
    }

    IEnumerator PlayOneMusic()
    {
        int num = 0;
        while (num < musicSounds.Length)
        {
            musicSource.clip = musicSounds[num].clip;
            musicSource.Play();
            yield return new WaitForSeconds(musicSounds[num].clip.length);

            num++;
            if (num >= musicSounds.Length)
            {
                num = 0;
            }
        } 
    }

    public void PlaySFX(string name) => PlaySFX(name, 1f);
    public void PlaySFX(string name, float gain)
    {
        Sound s = Array.Find(sfxSounds, x => string.Equals(x.name, name, StringComparison.OrdinalIgnoreCase));

        if (s == null)
        {
            Debug.LogWarning("Sound Not found, check spelling");
        }
        else
        {
            PlayClip(s.clip, gain);
        }
    }
    public void PlayClip(AudioClip clip, float gain = 1f)
    {
        if (sfxSource == null || clip == null || sfxPaused) return;
        sfxSource.PlayOneShot(clip, gain);
        SfxPlayed?.Invoke(clip.name);
    }
    public void PlayEnemyHit()
    {
        // A beam can damage an entire group in one frame; keep the mix readable.
        if (Time.time < nextEnemyHit) return;
        nextEnemyHit = Time.time + .08f;
        PlaySFX("GetHit", .35f);
    }
    public int PlaySFXLoop(string name)
    {
        Sound s = Array.Find(sfxSounds, x => string.Equals(x.name, name, StringComparison.OrdinalIgnoreCase));

        if (s == null)
        {
            Debug.LogWarning("Sound Not found, check spelling");
            return -1;
        }
        else
        {
            AudioSource sfx = PoolManager.Instance.
                SpawnFromSubPool(sfxSource.name.ToString(), transform).
                GetComponent<AudioSource>();
            
            sfx.clip = s.clip;
            sfx.loop = true;
            sfx.volume = sfxPaused ? 0 : sfxSource.volume;
            sfx.Play();
            SfxPlayed?.Invoke(s.clip.name);

            int id = PoolManager.Instance.GetPooledIndex(sfx.gameObject);
            
            if (!sfxSources.ContainsKey(id))
            { sfxSources.Add(id, sfx); }

            return id;
        }
    }
    public void StopSFXLoop(int sfxID)
    {
        if (!sfxSources.TryGetValue(sfxID, out var source)) return;
        if (source != null)
        {
            source.Stop();
            if (PoolManager.Instance != null) PoolManager.Instance.DespawnFromSubPool(source.gameObject, sfxID);
        }
        sfxSources.Remove(sfxID);
    }
    public void SfxVolumeChanged(float value)
    {
        sfxSource.volume = value;
        foreach (KeyValuePair<int, AudioSource> sfx in sfxSources)
        {
            if (sfx.Value != null) sfx.Value.volume = sfxPaused ? 0 : value;
        }
    }
    public void MusicVolumeChanged(float value)
    {
        musicSource.volume = value;
    }

    void SFXPause(bool pause)
    {
        sfxPaused = pause;
        if (pause)
        {
            foreach (KeyValuePair<int, AudioSource> sfx in sfxSources)
            {
                sfx.Value.volume = 0;
            }
        }
        else
        {
            foreach (KeyValuePair<int, AudioSource> sfx in sfxSources)
            {
                sfx.Value.volume = sfxSource.volume;
            }
        }
    }
}
