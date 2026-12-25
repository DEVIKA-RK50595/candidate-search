import { useState } from "react";
import { LoginView } from "./components/LoginView";
import { SearchView } from "./components/SearchView";

const TOKEN_KEY = "candidate_jwt";

export function App() {
  const [token, setToken] = useState<string | null>(() => localStorage.getItem(TOKEN_KEY));

  function handleLogin(nextToken: string) {
    localStorage.setItem(TOKEN_KEY, nextToken);
    setToken(nextToken);
  }

  function handleLogout() {
    localStorage.removeItem(TOKEN_KEY);
    setToken(null);
  }

  return (
    <main className="container">
      {token ? (
        <SearchView token={token} onLogout={handleLogout} />
      ) : (
        <LoginView onSuccess={handleLogin} />
      )}
    </main>
  );
}

export default App;