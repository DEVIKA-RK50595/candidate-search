import { useEffect, useState, type FormEvent } from "react";
import { searchCandidates, type CandidateItem } from "../api/candidatesApi";

const EDUCATION_OPTIONS = ["B.Tech", "M.Tech", "MBA", "MCA", "PhD"];

const DEFAULT_FILTERS = {
  minAge: "",
  maxAge: "",
  gender: "",
  location: "",
  education: [] as string[],
  createdFrom: "",
  createdTo: "",
  lastLoginFrom: "",
  lastLoginTo: "",
  sortBy: "createdAt" as "createdAt" | "lastLoginAt" | "age",
  sortOrder: "desc" as "asc" | "desc",
};

function calculateAge(dateOfBirth?: string | null): number | null {
  if (!dateOfBirth) return null;

  const [yearStr, monthStr, dayStr] = dateOfBirth.split("T")[0].split("-");
  const year = Number(yearStr);
  const month = Number(monthStr);
  const day = Number(dayStr);

  if (!year || !month || !day) return null;

  const today = new Date();
  let age = today.getFullYear() - year;

  const hasHadBirthdayThisYear =
    today.getMonth() + 1 > month ||
    (today.getMonth() + 1 === month && today.getDate() >= day);

  if (!hasHadBirthdayThisYear) {
    age -= 1;
  }

  return age >= 0 ? age : null;
}

interface Props {
  token: string;
  onLogout: () => void;
}

export function SearchView({ token, onLogout }: Props) {
  const [minAge, setMinAge] = useState("");
  const [maxAge, setMaxAge] = useState("");
  const [gender, setGender] = useState("");
  const [location, setLocation] = useState("");
  const [education, setEducation] = useState<string[]>([]);
  const [createdFrom, setCreatedFrom] = useState("");
  const [createdTo, setCreatedTo] = useState("");
  const [lastLoginFrom, setLastLoginFrom] = useState("");
  const [lastLoginTo, setLastLoginTo] = useState("");
  const [sortBy, setSortBy] = useState<"createdAt" | "lastLoginAt" | "age">("createdAt");
  const [sortOrder, setSortOrder] = useState<"asc" | "desc">("desc");

  const [page, setPage] = useState(1);
  const pageSize = 20;
  const [totalCount, setTotalCount] = useState(0);
  const [items, setItems] = useState<CandidateItem[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function runSearch(targetPage = page, override?: typeof DEFAULT_FILTERS) {
    setLoading(true);
    setError(null);
    try {
      const f = override ?? {
        minAge,
        maxAge,
        gender,
        location,
        education,
        createdFrom,
        createdTo,
        lastLoginFrom,
        lastLoginTo,
        sortBy,
        sortOrder,
      };

      const data = await searchCandidates(
        {
          page: targetPage,
          pageSize,
          minAge: f.minAge,
          maxAge: f.maxAge,
          gender: f.gender,
          location: f.location,
          education: f.education,
          createdFrom: f.createdFrom,
          createdTo: f.createdTo,
          lastLoginFrom: f.lastLoginFrom,
          lastLoginTo: f.lastLoginTo,
          sortBy: f.sortBy,
          sortOrder: f.sortOrder,
        },
        token,
        onLogout
      );
      setItems(data.items ?? []);
      setTotalCount(data.totalCount ?? 0);
      setPage(data.page ?? targetPage);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load candidates.");
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    runSearch(1);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  function toggleEducation(value: string) {
    setEducation((prev) =>
      prev.includes(value) ? prev.filter((item) => item !== value) : [...prev, value]
    );
  }

  function handleSubmit(e: FormEvent) {
    e.preventDefault();
    runSearch(1);
  }

  function handleReset() {
    setMinAge(DEFAULT_FILTERS.minAge);
    setMaxAge(DEFAULT_FILTERS.maxAge);
    setGender(DEFAULT_FILTERS.gender);
    setLocation(DEFAULT_FILTERS.location);
    setEducation(DEFAULT_FILTERS.education);
    setCreatedFrom(DEFAULT_FILTERS.createdFrom);
    setCreatedTo(DEFAULT_FILTERS.createdTo);
    setLastLoginFrom(DEFAULT_FILTERS.lastLoginFrom);
    setLastLoginTo(DEFAULT_FILTERS.lastLoginTo);
    setSortBy(DEFAULT_FILTERS.sortBy);
    setSortOrder(DEFAULT_FILTERS.sortOrder);
    runSearch(1, DEFAULT_FILTERS);
  }

  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize));

  return (
    <section>
      <header className="toolbar">
        <h2>Candidate Search</h2>
        <button type="button" onClick={onLogout}>Logout</button>
      </header>

      <form onSubmit={handleSubmit} className="filters">
        <label>
          Min Age
          <input type="number" placeholder="e.g. 20" value={minAge} onChange={(e) => setMinAge(e.target.value)} />
        </label>
        <label>
          Max Age
          <input type="number" placeholder="e.g. 30" value={maxAge} onChange={(e) => setMaxAge(e.target.value)} />
        </label>
        <label>
          Gender
          <select value={gender} onChange={(e) => setGender(e.target.value)}>
            <option value="">All genders</option>
            <option value="Female">Female</option>
            <option value="Male">Male</option>
            <option value="Other">Other</option>
          </select>
        </label>
        <label>
          Location
          <input type="text" placeholder="e.g. Kerala" value={location} onChange={(e) => setLocation(e.target.value)} />
        </label>

        <fieldset>
          <legend>Education</legend>
          {EDUCATION_OPTIONS.map((opt) => (
            <label key={opt}>
              <input
                type="checkbox"
                checked={education.includes(opt)}
                onChange={() => toggleEducation(opt)}
              />
              {opt}
            </label>
          ))}
        </fieldset>

        <label>
          Created From
          <input type="date" value={createdFrom} onChange={(e) => setCreatedFrom(e.target.value)} />
        </label>
        <label>
          Created To
          <input type="date" value={createdTo} onChange={(e) => setCreatedTo(e.target.value)} />
        </label>
        <label>
          Last Login From
          <input type="date" value={lastLoginFrom} onChange={(e) => setLastLoginFrom(e.target.value)} />
        </label>
        <label>
          Last Login To
          <input type="date" value={lastLoginTo} onChange={(e) => setLastLoginTo(e.target.value)} />
        </label>

        <label>
          Sort By
          <select value={sortBy} onChange={(e) => setSortBy(e.target.value as "createdAt" | "lastLoginAt" | "age")}>
            <option value="createdAt">Created At</option>
            <option value="lastLoginAt">Last Login</option>
            <option value="age">Age</option>
          </select>
        </label>
        <label>
          Order
          <select value={sortOrder} onChange={(e) => setSortOrder(e.target.value as "asc" | "desc")}>
            <option value="desc">Descending</option>
            <option value="asc">Ascending</option>
          </select>
        </label>

        <div className="filter-actions">
          <button type="submit" disabled={loading}>Search</button>
          <button type="button" onClick={handleReset} disabled={loading}>Reset</button>
        </div>
      </form>

      {loading && <p className="status">Loading candidates...</p>}
      {error && <div role="alert" className="error-banner">{error}</div>}

      {!loading && !error && items.length === 0 && (
        <p className="status">No candidates match your filters.</p>
      )}

      {!loading && !error && items.length > 0 && (
        <>
          <table>
            <thead>
              <tr>
                <th>Name</th>
                <th>Age</th>
                <th>Education</th>
                <th>Location</th>
                <th>Last Login</th>
              </tr>
            </thead>
            <tbody>
              {items.map((c) => (
                <tr key={c.id}>
                  <td>{c.name ?? c.fullName ?? "-"}</td>
                  <td>{c.age ?? calculateAge(c.dateOfBirth) ?? "-"}</td>
                  <td>{c.education ?? "-"}</td>
                  <td>{c.location ?? "-"}</td>
                  <td>{c.lastLoginAt ? new Date(c.lastLoginAt).toLocaleDateString() : "Never"}</td>
                </tr>
              ))}
            </tbody>
          </table>

          <div className="pagination">
            <button type="button" disabled={page <= 1 || loading} onClick={() => runSearch(page - 1)}>
              Previous
            </button>
            <span>Page {page} of {totalPages} ({totalCount} total)</span>
            <button type="button" disabled={page >= totalPages || loading} onClick={() => runSearch(page + 1)}>
              Next
            </button>
          </div>
        </>
      )}
    </section>
  );
}