/// <summary>
/// Sample test application that intentionally throws exceptions for testing the Saviour crash analyzer.
/// 
/// This application demonstrates various crash scenarios that the analyzer can detect and report.
/// It's designed to be monitored by the Saviour console application.
/// </summary>

namespace Saviour.Sample.TestApp;

using System;

/// <summary>
/// Simulates a business logic service with various error scenarios
/// </summary>
public class UserService
{
    public UserService()
    {
        Console.WriteLine("[TestApp] UserService initialized");
    }

    /// <summary>
    /// Simulates fetching user data - will throw NullReferenceException
    /// </summary>
    public void FetchUserData()
    {
        Console.WriteLine("[TestApp] Fetching user data...");
        string? userData = null;
        
        // This will crash with NullReferenceException (intentional for testing)
#pragma warning disable CS8602 // Dereference of a possibly null reference.
        var length = userData.Length; // <- Crash here!
#pragma warning restore CS8602 // Dereference of a possibly null reference.
    }

    /// <summary>
    /// Simulates database operation - will throw InvalidOperationException
    /// </summary>
    public void QueryDatabase()
    {
        Console.WriteLine("[TestApp] Querying database...");
        
        throw new InvalidOperationException("Database connection failed. Unable to connect to server.");
    }

    /// <summary>
    /// Simulates parsing operation - will throw FormatException
    /// </summary>
    public void ParseUserInput(string input)
    {
        Console.WriteLine($"[TestApp] Parsing input: {input}");
        
        // Intentionally try to parse an invalid value
        int value = int.Parse("not_a_number"); // <- Crash here!
    }
}

/// <summary>
/// Simulates a data processing pipeline
/// </summary>
public class DataProcessor
{
    public void ProcessArray()
    {
        Console.WriteLine("[TestApp] Processing array data...");
        
        int[] data = new int[5];
        
        // This will crash with IndexOutOfRangeException
        var value = data[100]; // <- Crash here!
    }

    public void DivideByZero()
    {
        Console.WriteLine("[TestApp] Attempting division...");
        
        int result = 100 / int.Parse("0"); // <- Crash here with DivideByZeroException!
    }
}

/// <summary>
/// Main program - demonstrates the Saviour crash analyzer
/// </summary>
class Program
{
    static void Main(string[] args)
    {
        Console.WriteLine("═══════════════════════════════════════════════════════════");
        Console.WriteLine("  Saviour Sample Test Application");
        Console.WriteLine("  This app is designed to be monitored by Saviour.exe");
        Console.WriteLine("═══════════════════════════════════════════════════════════");
        Console.WriteLine();

        // Keep going until user interrupts
        while (true)
        {
            Console.WriteLine("\nSelect a crash scenario to test:");
            Console.WriteLine("1. NullReferenceException (null property access)");
            Console.WriteLine("2. InvalidOperationException (database operation)");
            Console.WriteLine("3. FormatException (invalid input parsing)");
            Console.WriteLine("4. IndexOutOfRangeException (array bounds)");
            Console.WriteLine("5. DivideByZeroException (math error)");
            Console.WriteLine("6. Exit");
            Console.Write("\nChoose (1-6): ");

            var choice = Console.ReadLine() ?? string.Empty;

            try
            {
                switch (choice)
                {
                    case "1":
                        TestNullReference();
                        break;
                    case "2":
                        TestInvalidOperation();
                        break;
                    case "3":
                        TestFormatException();
                        break;
                    case "4":
                        TestIndexOutOfRange();
                        break;
                    case "5":
                        TestDivideByZero();
                        break;
                    case "6":
                        Console.WriteLine("\n[TestApp] Exiting gracefully...");
                        return;
                    default:
                        Console.WriteLine("Invalid choice. Try again.");
                        continue;
                }

                // If no exception was thrown, print success
                Console.WriteLine("[TestApp] Operation completed successfully!");
            }
            catch (Exception ex)
            {
                // Re-throw to be caught by Saviour's monitoring system
                Console.WriteLine($"[TestApp] Unhandled exception occurred: {ex.GetType().Name}");
                throw;
            }
        }
    }

    /// <summary>
    /// Test 1: NullReferenceException
    /// </summary>
    private static void TestNullReference()
    {
        Console.WriteLine("\n[TestApp] Starting Test 1: NullReferenceException...");
        var service = new UserService();
        service.FetchUserData(); // This will crash
    }

    /// <summary>
    /// Test 2: InvalidOperationException
    /// </summary>
    private static void TestInvalidOperation()
    {
        Console.WriteLine("\n[TestApp] Starting Test 2: InvalidOperationException...");
        var service = new UserService();
        service.QueryDatabase(); // This will crash
    }

    /// <summary>
    /// Test 3: FormatException
    /// </summary>
    private static void TestFormatException()
    {
        Console.WriteLine("\n[TestApp] Starting Test 3: FormatException...");
        var service = new UserService();
        service.ParseUserInput("abc123"); // This will crash
    }

    /// <summary>
    /// Test 4: IndexOutOfRangeException
    /// </summary>
    private static void TestIndexOutOfRange()
    {
        Console.WriteLine("\n[TestApp] Starting Test 4: IndexOutOfRangeException...");
        var processor = new DataProcessor();
        processor.ProcessArray(); // This will crash
    }

    /// <summary>
    /// Test 5: DivideByZeroException
    /// </summary>
    private static void TestDivideByZero()
    {
        Console.WriteLine("\n[TestApp] Starting Test 5: DivideByZeroException...");
        var processor = new DataProcessor();
        processor.DivideByZero(); // This will crash
    }
}
