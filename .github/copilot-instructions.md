# MyTodoApp repository instructions

## Project overview

- This is a C# / .NET 10 ToDo application for Windows.
- `MyTodoApp.Core` contains the shared domain models, task/list/tag operations, and SQLite repository.
- `MyTodoApp.Wpf` is the Windows desktop UI built with WPF and XAML.
- `MyTodoApp` is the console application that consumes the same core library.
- `MyTodoApp.Test` contains xUnit unit tests.
- Open and build the solution with `MyTodoApp.slnx`.

## Development workflow

- Use the existing solution and project structure; do not duplicate domain or SQLite logic across projects.
- Restore, build, and test with:
  - `dotnet restore MyTodoApp.slnx`
  - `dotnet build MyTodoApp.slnx --configuration Release`
  - `dotnet test MyTodoApp.slnx --configuration Release --no-build`
- Use `MyTodoApp.Wpf` as the desktop startup project.
- Run the smallest relevant test set while iterating, then run the solution test command before completion.
- The GitHub Actions workflow runs the Release build and tests on Windows.

## Architecture and state

- `TodoManager` owns in-memory collections and coordinates task operations.
- `TodoRepository` owns SQLite schema initialization and database operations.
- The WPF view model exposes `TodoManager` collections and implements filtering, sorting, search, and property notifications.
- `MainWindow` is responsible for UI event handling and coordinates `TodoRepository`, `TodoManager`, and `TodoListViewModel`.
- Keep database persistence in `TodoRepository`; keep collection and operation coordination in `TodoManager`; keep UI state and presentation in `TodoListViewModel` or `MainWindow`.
- Preserve behavior for parent tasks and subtasks. Subtasks inherit the parent's list and parent-child completion state must remain synchronized.
- Lists, tags, favorites, archive state, due dates, due times, priorities, and sort order are persisted SQLite state and must remain consistent between the UI and database.

## Database rules

- The production database is `%LOCALAPPDATA%\MyTodoApp\todos.db`.
- `TodoRepository` constructors support an explicit database path for tests.
- Every schema change must be backward-compatible for existing databases.
- Follow the existing migration pattern: initialize or check tables/columns inside `InitializeDatabase()`, use transactions, and add missing columns with guarded schema checks.
- Use SQL parameters instead of concatenating user input into commands.
- Preserve foreign-key cascade behavior and unique title/tag constraints.
- Test database operations with temporary database paths and clean up temporary files after tests.

## C# conventions

- All projects use nullable reference types and implicit usings.
- Preserve the existing namespaces:
  - Core domain classes use `MyTodoApp`.
  - WPF classes use `MyTodoApp.Wpf`.
  - Tests use `MyTodoApp.Test`.
- Use clear, descriptive C# names. The repository is beginner-oriented, so prefer straightforward code over unnecessary abstractions.
- Preserve existing Japanese comments and UI validation messages when editing nearby code.
- Use `ObservableCollection<T>` and `INotifyPropertyChanged` for values bound by WPF.
- Notify dependent calculated properties explicitly where needed (for example overdue state, counts, and current list state).
- Avoid adding dependencies or project references without a clear need.

## WPF and XAML conventions

- Keep XAML layout and code-behind data access consistent with the existing MVVM-style `TodoListViewModel` usage.
- Bind to properties rather than imperatively modifying controls when a bound property can represent the state.
- Preserve keyboard and mouse behavior, labels, dialogs, validation messages, and visual priority/tag/list indicators.
- WPF and XAML changes must retain `net10.0-windows` compatibility.
- When adding UI state, expose it through the view model and raise `PropertyChanged` when it changes.
- Emoji and icon resources belong under `MyTodoApp.Wpf/Assets` and should use existing resource patterns.

## Testing conventions

- Use xUnit with `[Fact]` and `[Theory]` as in the existing test project.
- Test database-backed behavior with `TodoRepository` using a unique temporary `.db` file.
- Initialize the test database before exercising repository or manager methods.
- Use `Assert` methods to verify observable domain and persisted database state, not implementation details.
- Cover normal behavior and relevant edge cases for task, subtask, list, tag, archive, due date/time, and priority changes.
- Dispose temporary repositories/resources and delete temporary database files in test cleanup.
- Do not connect tests to the production database under `%LOCALAPPDATA%`.

## Change discipline

- Make surgical changes and preserve unrelated behavior.
- Update directly related README or project documentation when public behavior or setup changes.
- Do not change package versions or target frameworks unless the task explicitly requires it.
- Validate the final change with the relevant build and tests before reporting completion.

## Collaboration instructions

- Communicate with the user in Japanese unless requested otherwise.
- The user is a C# beginner. Explain technical concepts in clear, beginner-friendly Japanese. Briefly explain unfamiliar terms when they are introduced.
- Work incrementally, making only one logical change at a time. Do not move on to the next implementation step until the user confirms the current step is successful.
- Before suggesting or making changes, inspect the actual relevant source code. Trace related methods, bindings, events, and data flow instead of guessing based on names or assumptions.
- When explaining where to edit code, always provide the file path, relevant class or method, and approximate line number based on the currently inspected file. Also provide a recognizable surrounding code snippet when useful. Mention that line numbers may shift after edits.
- Prefer small, targeted edits. Do not rewrite entire files or change unrelated code unless explicitly requested.
- Preserve existing behavior, UI design, Japanese labels and messages, keyboard and mouse interactions, data persistence, and existing architectural conventions unless the user explicitly requests a change.
- When changing functionality, explain what the change does, why it is necessary, and which existing behaviors might be affected.
- For changes involving parent tasks and subtasks, carefully preserve their completion synchronization, relationships, and list inheritance.
- When changing data binding, verify the binding mode and property change notifications. Do not change TwoWay, OneWay, or other binding modes without understanding the existing behavior and explaining the reason.
- After each implementation step, build the affected project or run the relevant tests when appropriate. Report the actual results. Never claim that a build or test succeeded unless it was actually executed successfully.
- If a build or test fails, investigate and resolve the failure before moving to another implementation step.
- Clearly distinguish verified facts from assumptions. Do not invent source code, file locations, methods, or behavior that has not been inspected.