/*
 * Stand-in for a Windows program that the container runs as a Linux program. It is installed in Wine as
 * powershell.exe and robocopy.exe. It passes its name, folder and arguments to run-linux-command and gives
 * back the output and the exit code.
 *
 * Wine can start a Linux program, but gives no handle to wait for it and cannot pass it a Windows pipe.
 * So everything goes through files in a temporary folder.
 */
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <wchar.h>

#define EXIT_BRIDGE_FAILED 125
#define POLL_MILLISECONDS 20
#define START_TIMEOUT_MILLISECONDS 60000
#define BUFFER_SIZE 65536

/* The helper is a Linux file. Wine shows the whole Linux file system as drive Z. */
static const WCHAR HELPER[] = L"Z:\\opt\\xbox360-build\\run-linux-command";

static WCHAR folder[MAX_PATH];
static WCHAR name[MAX_PATH];

static void fail(const char *action)
{
    fprintf(stderr, "Error: %ls stand-in: cannot %s (Windows error %lu)\n", name, action, GetLastError());
    exit(EXIT_BRIDGE_FAILED);
}

static const WCHAR *file_path(const WCHAR *file)
{
    static WCHAR path[MAX_PATH];
    swprintf(path, MAX_PATH, L"%ls\\%ls", folder, file);
    return path;
}

static HANDLE open_shared(const WCHAR *path)
{
    return CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, 0, NULL);
}

/* Writes a text as UTF-8 with a zero byte after it. */
static void write_text(HANDLE file, const WCHAR *text)
{
    int size = WideCharToMultiByte(CP_UTF8, 0, text, -1, NULL, 0, NULL, NULL);
    char *bytes = malloc(size);
    DWORD written;
    if (size == 0 || bytes == NULL)
    {
        fail("convert an argument");
    }
    WideCharToMultiByte(CP_UTF8, 0, text, -1, bytes, size, NULL, NULL);
    if (!WriteFile(file, bytes, size, &written, NULL) || written != (DWORD)size)
    {
        fail("write the arguments");
    }
    free(bytes);
}

static void write_arguments(int count, WCHAR **arguments)
{
    DWORD length = GetCurrentDirectoryW(0, NULL);
    WCHAR *current = malloc(length * sizeof(WCHAR));
    HANDLE file = CreateFileW(file_path(L"arguments"), GENERIC_WRITE, 0, NULL, CREATE_NEW, 0, NULL);
    int index;
    if (file == INVALID_HANDLE_VALUE || current == NULL || GetCurrentDirectoryW(length, current) == 0)
    {
        fail("write the arguments");
    }
    write_text(file, name);
    write_text(file, current);
    for (index = 1; index < count; index++)
    {
        write_text(file, arguments[index]);
    }
    CloseHandle(file);
    free(current);
}

/* Reads a small file with one number. Gives -1 while there is none. */
static long read_number(const WCHAR *file_name)
{
    char text[32];
    DWORD size = 0;
    HANDLE file = open_shared(file_path(file_name));
    if (file == INVALID_HANDLE_VALUE)
    {
        return -1;
    }
    if (!ReadFile(file, text, sizeof(text) - 1, &size, NULL))
    {
        size = 0;
    }
    CloseHandle(file);
    text[size] = 0;
    return size > 0 ? atol(text) : -1;
}

static void relay(HANDLE from, DWORD standard_handle)
{
    static char buffer[BUFFER_SIZE];
    DWORD size, written;
    while (ReadFile(from, buffer, sizeof(buffer), &size, NULL) && size > 0)
    {
        if (!WriteFile(GetStdHandle(standard_handle), buffer, size, &written, NULL))
        {
            /* The reader is gone, for example "powershell ... | findstr" that has seen enough. */
            return;
        }
    }
}

static BOOL is_running(long process)
{
    WCHAR path[MAX_PATH];
    swprintf(path, MAX_PATH, L"Z:\\proc\\%ld\\stat", process);
    return GetFileAttributesW(path) != INVALID_FILE_ATTRIBUTES;
}

static void start_helper(void)
{
    WCHAR command[2 * MAX_PATH];
    WCHAR linux_folder[MAX_PATH];
    WCHAR *character;
    STARTUPINFOW startup = { sizeof(startup) };
    PROCESS_INFORMATION process;
    wcscpy(linux_folder, folder + 2);
    for (character = linux_folder; *character; character++)
    {
        if (*character == '\\')
        {
            *character = '/';
        }
    }
    swprintf(command, 2 * MAX_PATH, L"\"%ls\" \"%ls\"", HELPER, linux_folder);
    if (!CreateProcessW(HELPER, command, NULL, NULL, FALSE, 0, NULL, NULL, &startup, &process))
    {
        fail("start run-linux-command");
    }
}

int wmain(int count, WCHAR **arguments)
{
    static const WCHAR *files[] = { L"arguments", L"process", L"output", L"errors", L"exit" };
    WCHAR program[MAX_PATH];
    HANDLE output, errors;
    DWORD start = GetTickCount();
    long process = -1;
    long exit_code = -1;
    int index;

    GetModuleFileNameW(NULL, program, MAX_PATH);
    _wsplitpath(program, NULL, NULL, name, NULL);
    _wcslwr(name);
    swprintf(folder, MAX_PATH, L"Z:\\tmp\\linux-command-%lu-%lu", GetCurrentProcessId(), start);
    if (!CreateDirectoryW(folder, NULL))
    {
        fail("create a folder in /tmp");
    }

    write_arguments(count, arguments);
    /* The files exist before the helper starts, so that reading can begin at once. */
    CloseHandle(CreateFileW(file_path(L"output"), GENERIC_WRITE, FILE_SHARE_READ, NULL, CREATE_NEW, 0, NULL));
    CloseHandle(CreateFileW(file_path(L"errors"), GENERIC_WRITE, FILE_SHARE_READ, NULL, CREATE_NEW, 0, NULL));
    output = open_shared(file_path(L"output"));
    errors = open_shared(file_path(L"errors"));
    if (output == INVALID_HANDLE_VALUE || errors == INVALID_HANDLE_VALUE)
    {
        fail("create the output files");
    }
    start_helper();

    while (exit_code < 0)
    {
        BOOL gone = process > 0 && !is_running(process);
        exit_code = read_number(L"exit");
        relay(output, STD_OUTPUT_HANDLE);
        relay(errors, STD_ERROR_HANDLE);
        if (exit_code < 0 && gone)
        {
            fail("get an exit code: run-linux-command ended early");
        }
        if (process < 0)
        {
            process = read_number(L"process");
            if (process < 0 && exit_code < 0 && GetTickCount() - start > START_TIMEOUT_MILLISECONDS)
            {
                fail("start run-linux-command in time");
            }
        }
        if (exit_code < 0)
        {
            Sleep(POLL_MILLISECONDS);
        }
    }

    CloseHandle(output);
    CloseHandle(errors);
    for (index = 0; index < (int)(sizeof(files) / sizeof(files[0])); index++)
    {
        DeleteFileW(file_path(files[index]));
    }
    RemoveDirectoryW(folder);
    return exit_code;
}
