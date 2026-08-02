namespace CLarp.Studio;

internal static class StudioDocumentPrompt
{
    public static bool ResolveUnsavedChanges(
        StudioEditorBuffer? document,
        StudioWorkspace workspace,
        Action<StudioOperationResult> showResult)
    {
        if (document is null)
        {
            return true;
        }

        StudioOperationResult? diskConflict =
            workspace.InspectDocumentDiskState(document);
        if (!document.IsDirty && diskConflict is null)
        {
            return true;
        }

        while (true)
        {
            Console.Clear();
            Console.ForegroundColor = TerminalTheme.Warning;
            Console.WriteLine(
                document.IsDirty && diskConflict is not null
                    ? "ALTERAÇÕES NÃO SALVAS E CONFLITO EXTERNO"
                    : document.IsDirty
                        ? "ALTERAÇÕES NÃO SALVAS"
                        : "O ARQUIVO MUDOU FORA DO EDITOR");
            Console.ResetColor();
            Console.WriteLine(document.FilePath);
            if (diskConflict is not null)
            {
                Console.WriteLine();
                Console.ForegroundColor = TerminalTheme.Error;
                Console.WriteLine(diskConflict.StandardError);
                Console.ResetColor();
                Console.WriteLine(
                    "Cancelar permite usar `save outro.clarp` "
                    + "sem sobrescrever a versão externa.");
            }

            Console.WriteLine();
            Console.WriteLine(
                "[S] Salvar   [D] Descartar   [C] Cancelar");
            Console.Write("Escolha: ");

            ConsoleKeyInfo key;
            try
            {
                key = Console.ReadKey(intercept: true);
            }
            catch (Exception exception) when (
                exception is IOException
                or InvalidOperationException)
            {
                return false;
            }
            if (key.Key is ConsoleKey.C or ConsoleKey.Escape)
            {
                return false;
            }

            if (key.Key == ConsoleKey.D)
            {
                return true;
            }

            if (key.Key == ConsoleKey.S)
            {
                StudioOperationResult result =
                    workspace.SaveDocument(document);
                showResult(result);
                return result.Completed;
            }
        }
    }
}
