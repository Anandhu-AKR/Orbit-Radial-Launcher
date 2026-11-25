namespace Orbit.Core.Interfaces;

public interface IProtectionService
{
    string Protect(string plainText);
    string Unprotect(string protectedText);
}
