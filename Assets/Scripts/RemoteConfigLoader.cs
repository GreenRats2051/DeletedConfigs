using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

public class RemoteConfigLoader : MonoBehaviour
{
    [Header("Config Settings")]
    public string url;
    public float timeOut = 10f;
    public ConfigFormat format = ConfigFormat.CSV;

    [Header("Validation")]
    public bool enableValidation = true;
    public int minDamage = 0;
    public float minCooldown = 0.1f;

    private string LocalConfigPath => Path.Combine(Application.persistentDataPath, "weapon_config.json");

    public enum ConfigFormat
    {
        CSV,
        JSON
    }

    public void Start()
    {
        StartCoroutine(LoadConfig());
    }

    private IEnumerator LoadConfig()
    {
        bool success = false;
        WeaponConfigContainer remoteData = null;

        using (UnityWebRequest www = UnityWebRequest.Get(url))
        {
            www.timeout = (int)timeOut;
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                string content = www.downloadHandler.text;
                remoteData = ParseConfig(content, format);

                if (remoteData != null && remoteData.weapons.Count > 0)
                {
                    SaveLocalConfig(remoteData);
                    success = true;
                    Debug.Log("Successfully loaded config from remote source");
                }
            }
            else
            {
                Debug.LogWarning($"Failed to load remote config: {www.error}");
            }
        }

        if (!success)
        {
            remoteData = LoadLocalConfig();

            if (remoteData != null)
            {
                Debug.Log("Loaded config from local cache");
            }
            else
            {
                Debug.LogError("Failed to load config from both remote and local sources");
                yield break;
            }
        }

        if (remoteData != null)
            ApplyConfig(remoteData);
    }

    private WeaponConfigContainer ParseConfig(string content, ConfigFormat configFormat)
    {
        try
        {
            List<WeaponConfig> weapons = new List<WeaponConfig>();

            switch (configFormat)
            {
                case ConfigFormat.CSV:
                    weapons = ParseCSV(content);
                    break;
                case ConfigFormat.JSON:
                    weapons = ParseJSON(content);
                    break;
            }

            if (enableValidation)
                weapons = ValidateWeapons(weapons);

            return new WeaponConfigContainer(weapons);
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to parse config: {e.Message}");
            return null;
        }
    }

    private List<WeaponConfig> ParseCSV(string csv)
    {
        List<WeaponConfig> weapons = new List<WeaponConfig>();
        string[] lines = csv.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string[] values = lines[i].Split(',');

            if (values.Length < 3)
            {
                Debug.LogWarning($"Skipping invalid line {i}: not enough columns");
                continue;
            }

            string id = values[0].Trim();
            string damageStr = values[1].Trim();
            string cooldownStr = values[2].Trim();

            if (!int.TryParse(damageStr, out int damage))
            {
                Debug.LogWarning($"Skipping line {i}: invalid damage value '{damageStr}'");
                continue;
            }

            if (!float.TryParse(cooldownStr, out float cooldown))
            {
                Debug.LogWarning($"Skipping line {i}: invalid cooldown value '{cooldownStr}'");
                continue;
            }

            weapons.Add(new WeaponConfig(id, damage, cooldown));
        }

        return weapons;
    }

    private List<WeaponConfig> ParseJSON(string json)
    {
        try
        {
            WeaponConfigContainer container = JsonConvert.DeserializeObject<WeaponConfigContainer>(json);
            return container?.weapons ?? new List<WeaponConfig>();
        }
        catch (Exception e)
        {
            Debug.LogError($"Failed to parse JSON: {e.Message}");
            return new List<WeaponConfig>();
        }
    }

    private List<WeaponConfig> ValidateWeapons(List<WeaponConfig> weapons)
    {
        List<WeaponConfig> validWeapons = new List<WeaponConfig>();
        int invalidCount = 0;

        foreach (var weapon in weapons)
        {
            bool isValid = true;

            if (weapon.damage < minDamage)
            {
                Debug.LogWarning($"Weapon {weapon.id}: damage {weapon.damage} is less than minimum {minDamage}");
                isValid = false;
            }

            if (weapon.cooldown < minCooldown)
            {
                Debug.LogWarning($"Weapon {weapon.id}: cooldown {weapon.cooldown} is less than minimum {minCooldown}");
                isValid = false;
            }

            if (string.IsNullOrEmpty(weapon.id))
                isValid = false;

            if (isValid)
                validWeapons.Add(weapon);
            else
                invalidCount++;
        }

        return validWeapons;
    }

    private void SaveLocalConfig(WeaponConfigContainer data)
    {
        try
        {
            string json = JsonConvert.SerializeObject(data, Formatting.Indented);
            File.WriteAllText(LocalConfigPath, json);
            Debug.Log($"Config saved locally to: {LocalConfigPath}");
        }
        catch (Exception e)
        {
            Debug.Log($"Failed to save local config: {e.Message}");
        }
    }

    private WeaponConfigContainer LoadLocalConfig()
    {
        try
        {
            if (File.Exists(LocalConfigPath))
            {
                string json = File.ReadAllText(LocalConfigPath);
                return JsonConvert.DeserializeObject<WeaponConfigContainer>(json);
            }
        }
        catch (Exception e)
        {
            Debug.Log($"Failed to load local config: {e.Message}");
        }

        return null;
    }

    private void ApplyConfig(WeaponConfigContainer data)
    {
        Debug.Log($"Applying {data.weapons.Count} weapon configurations:");

        foreach (var weaponConfig in data.weapons)
        {
            Weapon weapon = new Weapon(weaponConfig.id, weaponConfig.damage, weaponConfig.cooldown);
            weapon.LogStats();
        }
    }
}

[System.Serializable]
public class Weapon
{
    public string id;
    public int damage;
    public float cooldown;
    public bool isActive = true;

    public Weapon(string id, int damage, float cooldown)
    {
        this.id = id;
        this.damage = damage;
        this.cooldown = cooldown;
    }

    public void LogStats()
    {
        Debug.Log($"Weapon: {id} | Damage: {damage} | Cooldown: {cooldown:F2}s | Active: {isActive}");
    }

    public void ApplyConfig(WeaponConfig config)
    {
        this.damage = config.damage;
        this.cooldown = config.cooldown;
        Debug.Log($"Applied config to weapon: {id}");
    }
}

[System.Serializable]
public class WeaponConfig
{
    public string id;
    public int damage;
    public float cooldown;

    public WeaponConfig(string id, int damage, float cooldown)
    {
        this.id = id;
        this.damage = damage;
        this.cooldown = cooldown;
    }
}

[System.Serializable]
public class WeaponConfigContainer
{
    public List<WeaponConfig> weapons;

    public WeaponConfigContainer(List<WeaponConfig> weapons)
    {
        this.weapons = weapons;
    }
}