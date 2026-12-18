# Чекліст review (чернетка для коментарів у PR; у репозиторій не додавати)

Перед Approve перевірити:

- [ ] Назви станів однакові в Class Diagram, UC-03, UC-04 і State Machine (`AwaitingConfirmation`; у моїх файлах саме така).
- [ ] Назви статусів оголошення однакові всюди (раніше зустрічалось `Reserved` і `InBarter`).
- [ ] Поля й сутності з UC (`ExpiresAt`, `AuditLog`, `BarterParticipant`, `CancelledAt`, `CancelledBy`) є в Class Diagram.
- [ ] Нумерація FR у `requirements.md` збігається з RTM і з UC.
- [ ] Підписи й номери рисунків не дублюються і йдуть по порядку.
- [ ] Усі посилання між файлами відкриваються, Mermaid рендериться, SVG видно.
- [ ] Кожне UC має зв'язок із FR у RTM, а кожна гілка Activity Diagram відповідає потоку зі специфікації.
