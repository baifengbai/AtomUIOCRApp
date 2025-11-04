using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using AtomUI.Controls;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Newtonsoft.Json;

namespace AtomUIOCRApp;

public partial class MainWindow : AtomUI.Controls.Window
{
    private const string ConfigFilePath = @"ocr_config.json";
    private readonly HttpClient _httpClient;
    
    protected override Type StyleKeyOverride { get; } = typeof(AtomUI.Controls.Window);
    
    public MainWindow()
    {
        InitializeComponent();
        _httpClient = new HttpClient();
        LoadConfig();
    }
    
    // 保存配置
    private void SaveConfigButton_OnClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var config = new
            {
                ApiUrl = ApiUrlTextBox.Text,
                ApiKey = ApiKeyTextBox.Text
            };
            
            File.WriteAllText(ConfigFilePath, JsonConvert.SerializeObject(config, Formatting.Indented));
            StatusTextBlock.Text = "配置已保存";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"保存配置失败: {ex.Message}";
        }
    }
    
    // 加载配置
    private void LoadConfig()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                var configJson = File.ReadAllText(ConfigFilePath);
                dynamic config = JsonConvert.DeserializeObject(configJson);
                
                if (config != null)
                {
                    if (config.ApiUrl != null)
                        ApiUrlTextBox.Text = config.ApiUrl;
                    if (config.ApiKey != null)
                        ApiKeyTextBox.Text = config.ApiKey;
                }
            }
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"加载配置失败: {ex.Message}";
        }
    }
    
    // 选择图片
    private async void SelectImageButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = Avalonia.Controls.TopLevel.GetTopLevel(this);
        if (topLevel == null)
            return;
        
        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择图片文件",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("图片文件")
                {
                    Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif" }
                }
            }
        });
        
        if (files.Count > 0)
        {
            var file = files[0];
            ImagePathTextBox.Text = file.Path.LocalPath;
            
            // 显示图片
                try
                {
                    using (var stream = await file.OpenReadAsync())
                    {
                        var bitmap = new Bitmap(stream);
                        // 使用 Control.FindControl 方法查找控件
                        var selectedImage = ControlExtensions.FindControl<Image>(this, "SelectedImage");
                        if (selectedImage != null)
                        {
                            selectedImage.Source = bitmap;
                        }
                    }
                }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"加载图片失败: {ex.Message}";
            }
        }
    }
    
    // 执行OCR
    private async void ExecuteOcrButton_OnClick(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(ApiUrlTextBox.Text))
        {
            StatusTextBlock.Text = "请输入API URL";
            return;
        }
        
        if (string.IsNullOrEmpty(ApiKeyTextBox.Text))
        {
            StatusTextBlock.Text = "请输入API Key";
            return;
        }
        
        if (string.IsNullOrEmpty(ImagePathTextBox.Text) || !File.Exists(ImagePathTextBox.Text))
        {
            StatusTextBlock.Text = "请选择有效的图片文件";
            return;
        }
        
        StatusTextBlock.Text = "正在执行OCR识别...";
        ResultTextBlock.Text = "";
        
        try
        {
            await PerformOcr();
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"执行失败: {ex.Message}";
        }
    }
    
    // 执行OCR调用
    private async Task PerformOcr()
    {
        // 固定API URL
        string apiUrl = "https://www.sophnet.com/api/open-apis/v1/chat/completions";
        
        // 读取图片并转换为base64
        byte[] imageData = File.ReadAllBytes(ImagePathTextBox.Text);
        string base64Image = Convert.ToBase64String(imageData);
        
        // 直接构建JSON字符串，避免类型推断问题
        string jsonContent = $@"{{
            ""messages"": [
                {{
                    ""role"": ""system"",
                    ""content"": ""<image>\nFree OCR.""
                }},
                {{
                    ""role"": ""user"",
                    ""content"": [
                        {{
                            ""type"": ""image_url"",
                            ""image_url"": {{
                                ""url"": ""data:image/jpeg;base64,{base64Image}""
                            }}
                        }}
                    ]
                }}
            ],
            ""model"": ""DeepSeek-OCR"",
            ""stream"": false
        }}";
        var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");
        
        // 设置请求头
        _httpClient.DefaultRequestHeaders.Clear();
        _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {ApiKeyTextBox.Text}");
        // 不需要手动设置Content-Type，StringContent会自动处理
        
        // 发送请求
        var response = await _httpClient.PostAsync(apiUrl, content);
        response.EnsureSuccessStatusCode();
        
        // 处理响应
        var responseJson = await response.Content.ReadAsStringAsync();
        dynamic responseObj = JsonConvert.DeserializeObject(responseJson);
        
        if (responseObj != null && responseObj.choices != null && responseObj.choices.Count > 0)
        {
            string result = responseObj.choices[0].message.content;
            ResultTextBlock.Text = result;
            StatusTextBlock.Text = "OCR识别完成";
        }
        else
        {
            ResultTextBlock.Text = responseJson;
            StatusTextBlock.Text = "无法解析API响应，请查看原始响应";
        }
    }
}