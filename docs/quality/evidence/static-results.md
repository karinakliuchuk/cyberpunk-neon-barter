## Результат статичного аналізу

- Початковий коміт: e590146a 
- Проєкт і початковий аналіз: https://sonarcloud.io/project/overview?id=karinakliuchuk_cyberpunk-neon-barter
- Версії сервера та сканера: SonarCloud (Automatic Analysis)
- Профіль правил і область аналізу: Sonar way (C# / JS), весь код
- Правило 1: Prefer Number.parseInt over parseInt (Maintainability)
- Розташування 1: src/CyberpunkNeonBarter.Api/wwwroot/index.html (рядки 200, 201, 202)
- Правило 2: Await RunAsync instead (Reliability)
- Розташування 2: src/CyberpunkNeonBarter.Api/Program.cs (рядок 129)
- Можлива проблема та її наслідок: Використання глобальної функції parseInt та синхронного Run() є поганою практикою, що ускладнює підтримку коду та може призводити до блокування потоків.
- Рішення та пов'язана задача: Виправить Ян (Задача на Канбан-дошці).