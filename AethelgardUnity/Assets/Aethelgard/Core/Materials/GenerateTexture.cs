// ── GENERATE TEXTURES - Procedural Texture Creation (Unity) ──

using UnityEngine;
using System.Collections.Generic;

namespace Aethelgard.Materials
{
    /// <summary>Генерация текстур для локаций из шейдера</summary>
    public class GenerateTexture : MonoBehaviour
    {
        // Параметры генерации
        public int width = 64;
        public int height = 64;
        
        // Материал (из Unity)
        [SerializeField] private Material _brickMat;
        [SerializeField] private Material _stoneMat;
        [SerializeField] private Material _woodMat;
        
        /// <summary>Создать текстуру здания (кирпич)</summary>
        public Texture2D GetVillageTexture()
        {
            var texture = new Texture2D(width, height);
            
            // Генерация по освещению и деталям
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    // UV координаты для шейдера
                    Vector2 uv = new Vector2(x / (float)width, y / (float)height);
                    
                    // Нормаль поверхности для освещения
                    Vector3 normal = CalculateNormal(uv);
                    
                    // Цвет из Shader
                    Color color = _brickMat.GetColor(normal, uv);
                    
                    // Применение цвета к текстуре
                    texture.SetPixel(x, y, color);
                }
            
            texture.Apply();
            return texture;
        }
        
        /// <summary>Создать текстуру камня</summary>
        public Texture2D GetStoneTexture()
        {
            var texture = new Texture2D(width, height);
            
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    Vector2 uv = new Vector2(x / (float)width, y / (float)height);
                    Vector3 normal = CalculateNormal(uv);
                    
                    Color color = _stoneMat.GetColor(normal, uv);
                    texture.SetPixel(x, y, color);
                }
            
            texture.Apply();
            return texture;
        }
        
        /// <summary>Создать текстуру травы</summary>
        public Texture2D GetGrassTexture()
        {
            var texture = new Texture2D(width, height);
            
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    Vector2 uv = new Vector2(x / (float)width, y / (float)height);
                    Vector3 normal = CalculateNormal(uv);
                    
                    Color color = _woodMat.GetColor(normal, uv);
                    texture.SetPixel(x, y, color);
                }
            
            texture.Apply();
            return texture;
        }
        
        // ── Вспомогательные методы ──
        
        /// <summary>Рассчитать нормаль поверхности для освещения</summary>
        public Vector3 CalculateNormal(Vector2 uv)
        {
            // Упрощённая модель нормали (вертикальная поверхность)
            return new Vector3(0f, 1f, 0f);
        }
    }
    
    /// <summary>Класс для создания спрайтов из процедурных текстур</summary>
    public class TextureSprite : Sprite
    {
        // Текстура для отрисовки
        private Texture2D _texture;
        
        public Texture2D Texture
        {
            get => _texture;
            set 
            { 
                _texture = value;
                spriteData.SetTexture(value);
            }
        }
        
        // Размеры спрайта (ширина/высота в пикселях)
        [SerializeField] private int width = 64;
        [SerializeField] private int height = 64;
        
        public void SetTextureFromMaterial(Material mat, Vector2 uv)
        {
            // Создание текстуры из Material (Shader)
            var shader = new Shader("Aethelgard/Brick");
            _texture = GetTextureFromShader(mat, uv);
            spriteData.SetTexture(_texture);
        }
        
        private Texture2D GetTextureFromShader(Material mat, Vector2 uv)
        {
            // Генерация текстуры из Shader
            return new Texture2D(width, height);
        }
    }
    
    /// <summary>Менеджер текстур для Unity</summary>
    public static class TextureManager
    {
        // Хранение генерированных текстур
        private static readonly Dictionary<string, Texture2D> _textures = new();
        
        // Получение текстуры из Shader с указанными параметрами
        public static Texture2D GetTexture(string name, Vector3 sunDir)
        {
            if (!_textures.ContainsKey(name))
                GenerateAndStore(name, sunDir);
            
            return _textures[name];
        }
        
        private static void GenerateAndStore(string name, Vector3 sunDir)
        {
            // Генерация текста из Shader
            var shader = new Shader("Aethelgard/Texture");
            var texture = GetTextureFromShader(shader);
            
            _textures[name] = texture;
        }
        
        // Создание спрайта из текстуры
        public static Sprite CreateSprite(string name, Vector2 uv)
        {
            var sprite = new TextureSprite();
            sprite.texture.SetTextureFromMaterial(_textures[name], uv);
            return sprite;
        }
    }
    
    /// <summary>Класс для отрисовки процедурных текстур в Unity</summary>
    public class ProceduralTextureRenderer : MonoBehaviour
    {
        [SerializeField] private Material _brickMat;
        [SerializeField] private Sprite _sprite;
        
        // Метод отрисовки текстуры с материалами
        void Start()
        {
            Renderer renderer = GetComponent<Renderer>();
            
            // Применение материала к текстурам
            if (renderer.material != null)
                renderer.material.SetColor("_Color", Color.white);
        }
    }
}
