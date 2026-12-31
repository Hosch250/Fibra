import { createRoot } from "react-dom/client";
import { FormPage } from "./FormPage.jsx";
import { RowsPage } from "./RowsPage.jsx";
import { TreePage } from "./TreePage.jsx";

// The part of the address after "#" chooses what is measured.
const pages = { "#form": FormPage, "#tree": TreePage };
const Page = pages[location.hash] ?? RowsPage;
createRoot(document.getElementById("app")).render(<Page/>);
