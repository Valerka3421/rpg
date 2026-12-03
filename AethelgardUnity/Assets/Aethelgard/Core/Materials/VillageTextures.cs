// ── VILLAGE TEXTURES - Procedural Generation (Unity Shader) ──
// Оптимизация: процедурные текстуры вместо изображений для производительности

using System;
using UnityEngine;
#if UNITY_2019_3_OR_NEWER
using UnityEngine.Rendering;
#endif

namespace Aethelgard.Materials
{
    /// <summary>Шейдер для текстуры деревни (визуализация)</summary>
    public class VillageShader : Shader
    {
        // Входы шейдера
        int _texWidth;
        int _texHeight;
        
        // Параметры освещения
        float3 ambientLight;
        float3 sunDir;
        float sunIntensity;
        
        // Цвета (для разных типов зданий)
        float4 wallColor;
        float4 roofColor;
        float4 doorColor;
        
        // Детализация
        int detailLevel;
        
        // Формы ландшафта
        float groundHeight;
        float terrainDetail;
        
        // Металлический блеск (для каменных зданий)
        float metalReflect;
        
        void RenderShader(ShaderGUI shaderGUI, VertexData vertexData, int index) {
            GL.PushMatrix(vertexData.matrix);
            VertexTexture shaderVertex = new VertexTexture
            {
                Position = new Vector3(0.0f, 0.0f, -50.0f),
                UV = new Vector2((float)index / vertexData.texWidth, (float)index / vertexData.texHeight)
            };
            
            GL.MultMatrix(vertexData.matrix);
            shaderGUI.SetTextureVertexMode(shaderVertex);
            shaderGUI.SetVertexAttributes(shaderVertex);
            
            // Отрисовка с тенями и освещением
            float3 viewDirection = new Vector3(0.0f, 1.0f, -1.0f).normalized;
            float3 surfaceNormal = new Vector3(vertexData.uv.x, vertexData.uv.y, 0.5f).normalized;
            
            // Простейшая модель освещения (Lambert + Phong)
            float ambientStrength = dot(viewDirection, sunDir);
            float4 color = GetColor(vertexData.uv, surfaceNormal);
            
            shaderGUI.SetVertexAttributes(new VertexTexture
            {
                Position = new Vector3(0.0f, 0.0f, -50.0f),
                UV = new Vector2((float)index / vertexData.texWidth, (float)index / vertexData.texHeight)
            });
            
            RenderShader(shaderGUI);
            
            GL.PopMatrix();
        }
        
        float3 GetColor(UV uv, float3 normal) {
            // Базовый цвет материала
            float3 baseColor = new Vector3(0.7f, 0.65f, 0.6f);
            
            // Освещение
            float light = dot(sunDir, normal) * sunIntensity;
            float4 color = new Vector4(baseColor + (ambientLight + light) * 0.2f);
            
            // Металлический блеск
            float3 viewDir = new Vector3(0.0f, 1.0f, -1.0f).normalized;
            float3 reflectDir = reflect(viewDir, normal);
            float metallicShine = dot(reflectDir, sunDir) * metalReflect;
            
            return color.rgb + metallicShine;
        }
    }
    
    /// <summary>Материал для кирпичных домов деревни</summary>
    public class BrickHouseMaterial : Material
    {
        public Texture2D brickWallTexture;
        
        public override float GetColor(float3 normal, UV uv)
        {
            // Базовый цвет кирпича с вариацией
            Color baseColor = new Color(0.8f, 0.6f, 0.45f);
            
            // Текстурирование кирпичей (простое шумоподавление)
            float noiseX = 1.0f / (uv.x * 2 + detailLevel);
            float noiseY = 1.0f / (uv.y * 2 + detailLevel);
            Color variation = new Color(
                noiseX,
                noiseY,
                new Color(baseColor.r - 0.1f, baseColor.g - 0.1f, baseColor.b - 0.1f).GetRandom());
            
            // Освещение (Lambert)
            float3 sunDir = new Vector3(1.0f, 1.0f, 1.0f).normalized;
            float ambientStrength = dot(sunDir, normal);
            Color litColor = baseColor + (ambientStrength * 0.2f);
            
            return litColor.rgb + variation;
        }
    }
    
    /// <summary>Материал для каменных зданий</summary>
    public class StoneBuildingMaterial : Material
    {
        public Texture2D stoneTexture;
        
        public override float GetColor(float3 normal, UV uv)
        {
            // Базовый цвет камня (серый с вариациями)
            Color baseColor = new Color(0.6f, 0.55f, 0.5f);
            
            // Текстура каменных блоков
            float noiseX = 1.0f / (uv.x * detailLevel + 2);
            float noiseY = 1.0f / (uv.y * detailLevel + 2);
            Color variation = new Color(
                noiseX * 0.2f,
                noiseY * 0.2f,
                new Color(baseColor.r - 0.15f, baseColor.g - 0.1f, baseColor.b - 0.15f).GetRandom());
            
            // Тени и освещение
            float3 sunDir = new Vector3(1.0f, 1.0f, 1.0f).normalized;
            float ambientStrength = dot(sunDir, normal);
            Color litColor = baseColor + (ambientStrength * 0.15f);
            
            // Металлический блеск для каменных стен
            float metallicShine = 0.05f;
            
            return litColor.rgb + variation + new Color(metallicShine, metallicShine, metallicShine) * 0.3f;
        }
    }
    
    /// <summary>Материал для деревянных крыш</summary>
    public class RoofMaterial : Material
    {
        public Texture2D woodenRoofTexture;
        
        public override float GetColor(float3 normal, UV uv)
        {
            // Базовый цвет дерева (коричневый с вариациями)
            Color baseColor = new Color(0.5f, 0.3f, 0.1f);
            
            // Текстурирование деревянных досок
            float noiseX = 1.0f / (uv.x * detailLevel + 3);
            float noiseY = 1.0f / (uv.y * detailLevel + 3);
            Color variation = new Color(
                noiseX * 0.3f,
                noiseY * 0.3f,
                new Color(baseColor.r - 0.1f, baseColor.g - 0.15f, baseColor.b - 0.2f).GetRandom());
            
            // Тени для 3D крыш
            float3 sunDir = new Vector3(1.0f, 1.0f, 1.0f).normalized;
            float ambientStrength = dot(sunDir, normal);
            Color litColor = baseColor + (ambientStrength * 0.25f);
            
            // Металлический блеск для деревянных крыш
            float metallicShine = 0.08f;
            
            return litColor.rgb + variation + new Color(metallicShine, metallicShine, metallicShine) * 0.4f;
        }
    }
    
    /// <summary>Материал для деревянного пола (деревянные дома)</summary>
    public class WoodenFloorMaterial : Material
    {
        public Texture2D woodenFloorTexture;
        
        public override float GetColor(float3 normal, UV uv)
        {
            // Базовый цвет дерева
            Color baseColor = new Color(0.4f, 0.3f, 0.15f);
            
            // Текстурирование деревянных досок
            float noiseX = 1.0f / (uv.x * detailLevel + 2);
            float noiseY = 1.0f / (uv.y * detailLevel + 2);
            Color variation = new Color(
                noiseX * 0.25f,
                noiseY * 0.25f,
                new Color(baseColor.r - 0.15f, baseColor.g - 0.2f, baseColor.b - 0.3f).GetRandom());
            
            // Тени для 3D полов
            float3 sunDir = new Vector3(1.0f, 1.0f, 1.0f).normalized;
            float ambientStrength = dot(sunDir, normal);
            Color litColor = baseColor + (ambientStrength * 0.2f);
            
            // Металлический блеск для деревянных полов
            float metallicShine = 0.03f;
            
            return litColor.rgb + variation + new Color(metallicShine, metallicShine, metallicShine) * 0.5f;
        }
    }
    
    /// <summary>Материал для травянистых полей</summary>
    public class GrassFieldMaterial : Material
    {
        public Texture2D grassTexture;
        
        public override float GetColor(float3 normal, UV uv)
        {
            // Базовый цвет травы (зелёный с вариациями)
            Color baseColor = new Color(0.4f, 0.75f, 0.25f);
            
            // Текстурирование травы (простое шумоподавление)
            float noiseX = 1.0f / (uv.x * detailLevel + 5);
            float noiseY = 1.0f / (uv.y * detailLevel + 5);
            Color variation = new Color(
                noiseX,
                noiseY,
                new Color(baseColor.r - 0.1f, baseColor.g - 0.2f, baseColor.b - 0.1f).GetRandom());
            
            // Тени для 3D полей
            float3 sunDir = new Vector3(1.0f, 1.0f, 1.0f).normalized;
            float ambientStrength = dot(sunDir, normal);
            Color litColor = baseColor + (ambientStrength * 0.2f);
            
            // Металлический блеск для травы
            float metallicShine = 0.02f;
            
            return litColor.rgb + variation + new Color(metallicShine, metallicShine, metallicShine) * 0.6f;
        }
    }
    
    /// <summary>Материал для камня и земли</summary>
    public class EarthMaterial : Material
    {
        public Texture2D earthTexture;
        
        public override float GetColor(float3 normal, UV uv)
        {
            // Базовый цвет (коричневый с вариациями)
            Color baseColor = new Color(0.5f, 0.4f, 0.2f);
            
            // Текстурирование земли (простое шумоподавление)
            float noiseX = 1.0f / (uv.x * detailLevel + 2);
            float noiseY = 1.0f / (uv.y * detailLevel + 2);
            Color variation = new Color(
                noiseX,
                noiseY,
                new Color(baseColor.r - 0.15f, baseColor.g - 0.1f, baseColor.b - 0.2f).GetRandom());
            
            // Тени для 3D земли
            float3 sunDir = new Vector3(1.0f, 1.0f, 1.0f).normalized;
            float ambientStrength = dot(sunDir, normal);
            Color litColor = baseColor + (ambientStrength * 0.15f);
            
            // Металлический блеск для земли
            float metallicShine = 0.03f;
            
            return litColor.rgb + variation + new Color(metallicShine, metallicShine, metallicShine) * 0.4f;
        }
    }
    
    /// <summary>Материал для воды</summary>
    public class WaterMaterial : Material
    {
        public Texture2D waterTexture;
        
        public override float GetColor(float3 normal, UV uv)
        {
            // Базовый цвет (синий с вариациями)
            Color baseColor = new Color(0.1f, 0.4f, 0.8f);
            
            // Текстурирование воды (простое шумоподавление)
            float noiseX = 1.0f / (uv.x * detailLevel + 3);
            float noiseY = 1.0f / (uv.y * detailLevel + 3);
            Color variation = new Color(
                noiseX,
                noiseY,
                new Color(baseColor.r - 0.15f, baseColor.g - 0.2f, baseColor.b - 0.3f).GetRandom());
            
            // Тени для 3D воды
            float3 sunDir = new Vector3(1.0f, 1.0f, 1.0f).normalized;
            float ambientStrength = dot(sunDir, normal);
            Color litColor = baseColor + (ambientStrength * 0.2f);
            
            // Металлический блеск для воды
            float metallicShine = 0.05f;
            
            return litColor.rgb + variation + new Color(metallicShine, metallicShine, metallicShine) * 0.8f;
        }
    }
    
    /// <summary>Материал для камня</summary>
    public class StoneMaterial : Material
    {
        public Texture2D stoneTexture;
        
        public override float GetColor(float3 normal, UV uv)
        {
            // Базовый цвет (серый с вариациями)
            Color baseColor = new Color(0.6f, 0.55f, 0.5f);
            
            // Текстурирование камня
            float noiseX = 1.0f / (uv.x * detailLevel + 2);
            float noiseY = 1.0f / (uv.y * detailLevel + 2);
            Color variation = new Color(
                noiseX * 0.2f,
                noiseY * 0.2f,
                new Color(baseColor.r - 0.15f, baseColor.g - 0.1f, baseColor.b - 0.15f).GetRandom());
            
            // Тени для 3D камня
            float3 sunDir = new Vector3(1.0f, 1.0f, 1.0f).normalized;
            float ambientStrength = dot(sunDir, normal);
            Color litColor = baseColor + (ambientStrength * 0.15f);
            
            // Металлический блеск для камня
            float metallicShine = 0.03f;
            
            return litColor.rgb + variation + new Color(metallicShine, metallicShine, metallicShine) * 0.4f;
        }
    }
}
