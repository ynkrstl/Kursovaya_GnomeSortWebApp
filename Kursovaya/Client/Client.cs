using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ClientApp
{
    class ClientProgram
    {
        static async Task Main()
        {
            string? token = null; // Используем nullable тип
            var client = new HttpClient { BaseAddress = new Uri("http://localhost:5000/") };

            while (true)
            {
                Console.WriteLine("\n1. Регистрация\n2. Вход\n3. Сортировка\n4. История\n5. Удалить историю\n6. Сменить пароль\n7. Выход из профиля\n8. Выход из приложения");
                var c = Console.ReadLine();

                if (c == "1")
                {
                    Console.Write("Логин: "); var u = Console.ReadLine();
                    Console.Write("Пароль: "); var p = Console.ReadLine();
                    var r = await client.PostAsJsonAsync("/register", new { Username = u, Password = p });
                    Console.WriteLine(r.IsSuccessStatusCode ? "OK" : "Ошибка: " + await r.Content.ReadAsStringAsync());
                }

                if (c == "2")
                {
                    Console.Write("Логин: "); var u = Console.ReadLine();
                    Console.Write("Пароль: "); var p = Console.ReadLine();
                    var r = await client.PostAsJsonAsync("/login", new { Username = u, Password = p });

                    if (!r.IsSuccessStatusCode)
                    {
                        Console.WriteLine("Ошибка: " + await r.Content.ReadAsStringAsync());
                        continue;
                    }

                    var json = await r.Content.ReadFromJsonAsync<JsonElement>();
                    
                    // ПРАВИЛЬНОЕ извлечение токена
                    if (json.TryGetProperty("token", out var tokenProperty))
                    {
                        token = tokenProperty.GetString();
                        Console.WriteLine($"Вход выполнен. Токен получен (длина: {token?.Length})");
                        Console.WriteLine($"Первые 20 символов токена: {token?.Substring(0, Math.Min(token?.Length ?? 0, 20))}...");
                    }
                    else
                    {
                        Console.WriteLine("Ошибка: токен не найден в ответе");
                        Console.WriteLine("Полный ответ: " + json.ToString());
                    }
                }

                if (c == "3")
                {
                    if (string.IsNullOrEmpty(token)) 
                    { 
                        Console.WriteLine("Сначала войдите"); 
                        continue; 
                    }

                    Console.Write("1. Ввести массив вручную\n2. Сгенерировать случайный массив\nВыбор: ");
                    var choice = Console.ReadLine();
                    string? input = null;
                    int size = 0;

                    if (choice == "1")
                    {
                        Console.Write("Массив через запятую: ");
                        input = Console.ReadLine();
                    }
                    else if (choice == "2")
                    {
                        Console.Write("Размер массива: ");
                        int.TryParse(Console.ReadLine(), out size);
                    }

                    try
                    {
                        // 1. Создаем HTTP-клиент с общими настройками
                        using var httpClient = new HttpClient();
                        httpClient.BaseAddress = new Uri("http://localhost:5000/");
                        
                        // 2. Устанавливаем заголовок Authorization ПРАВИЛЬНО
                        // Удаляем возможные пробелы или лишние символы в токене
                        var cleanToken = token?.Trim();
                        Console.WriteLine($"Токен (первые 50 символов): {cleanToken?.Substring(0, Math.Min(50, cleanToken.Length))}...");
                        Console.WriteLine($"Длина токена: {cleanToken?.Length}");
                        
                        // Проверяем формат токена
                        if (!cleanToken?.Contains(".") ?? false)
                        {
                            Console.WriteLine("ОШИБКА: Токен не содержит точку (неверный формат JWT)!");
                        }
                        
                        httpClient.DefaultRequestHeaders.Authorization = 
                            new AuthenticationHeaderValue("Bearer", cleanToken);
                        
                        // 3. Отправляем запрос
                        Console.WriteLine($"Отправляем запрос на сортировку...");
                        
                        var requestData = new
                        {
                            numbers = input,
                            randomSize = size
                        };
                        
                        Console.WriteLine($"JSON запрос: {JsonSerializer.Serialize(requestData)}");
                        
                        var response = await httpClient.PostAsJsonAsync("/api/sort/gnome", requestData);
                        
                        Console.WriteLine($"Статус ответа: {(int)response.StatusCode} {response.StatusCode}");
                        
                        if (!response.IsSuccessStatusCode)
                        {
                            var errorContent = await response.Content.ReadAsStringAsync();
                            Console.WriteLine($"Ошибка {response.StatusCode}: {errorContent}");
                            
                            // Если 401 - возможно токен поврежден
                            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                            {
                                Console.WriteLine("Токен недействителен. Попробуйте войти заново.");
                                token = null;
                            }
                            continue;
                        }
                        
                        // 4. Обрабатываем успешный ответ
                        var responseContent = await response.Content.ReadAsStringAsync();
                        Console.WriteLine($"Успешный ответ: {responseContent}");
                        
                        try
                        {
                            var resultJson = JsonDocument.Parse(responseContent).RootElement;
                            
                            if (resultJson.ValueKind == JsonValueKind.Array)
                            {
                                var sorted = resultJson.EnumerateArray().Select(x => x.GetInt32()).ToArray();
                                Console.WriteLine($"Отсортированный массив ({sorted.Length} элементов): " + string.Join(", ", sorted));
                            }
                            else
                            {
                                Console.WriteLine("Неожиданный формат ответа: " + resultJson.ValueKind);
                            }
                        }
                        catch (JsonException jsonEx)
                        {
                            Console.WriteLine($"Ошибка парсинга JSON: {jsonEx.Message}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Исключение: {ex.Message}");
                    }
                }

                if (c == "4")
                {
                    if (string.IsNullOrEmpty(token)) { Console.WriteLine("Сначала войдите"); continue; }

                    var req = new HttpRequestMessage(HttpMethod.Get, "/api/history");
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    var r = await client.SendAsync(req);

                    if (!r.IsSuccessStatusCode)
                    {
                        Console.WriteLine("Ошибка: " + await r.Content.ReadAsStringAsync());
                        continue;
                    }

                    var historyJson = await r.Content.ReadFromJsonAsync<JsonElement>();
                    
                    if (historyJson.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in historyJson.EnumerateArray())
                        {
                            var input = item.GetProperty("Input").GetString();
                            var result = item.GetProperty("Result").GetString();
                            var time = item.GetProperty("Time").GetInt64();
                            Console.WriteLine($"Ввод: {input}, Результат: {result}, Время: {time}ms");
                        }
                    }
                    else
                    {
                        Console.WriteLine("Неожиданный формат истории: " + historyJson.ToString());
                    }
                }

                if (c == "5")
                {
                    if (string.IsNullOrEmpty(token)) { Console.WriteLine("Сначала войдите"); continue; }

                    var req = new HttpRequestMessage(HttpMethod.Delete, "/api/history/delete");
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    var r = await client.SendAsync(req);

                    Console.WriteLine(r.IsSuccessStatusCode ? "История удалена" : "Ошибка: " + await r.Content.ReadAsStringAsync());
                }

                if (c == "6")
                {
                    if (string.IsNullOrEmpty(token)) { Console.WriteLine("Сначала войдите"); continue; }

                    Console.Write("Новый пароль: "); var newPass = Console.ReadLine();
                    var req = new HttpRequestMessage(HttpMethod.Post, "/api/change-password");
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    req.Content = JsonContent.Create(new { NewPassword = newPass });
                    var r = await client.SendAsync(req);

                    Console.WriteLine(r.IsSuccessStatusCode ? "Пароль изменён" : "Ошибка: " + await r.Content.ReadAsStringAsync());
                }

                if (c == "7") 
                { 
                    token = null; 
                    Console.WriteLine("Выход из профиля выполнен"); 
                }
                if (c == "8") break;
            }
        }
    }
}