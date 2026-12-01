namespace GameStore.Api.Auth
{
    public interface ITokenService
    {
        // not async since creating a token doesnt wait on a database or network call, it just creates a string in memory
        string CreateToken(string username,string role);
    }
}
