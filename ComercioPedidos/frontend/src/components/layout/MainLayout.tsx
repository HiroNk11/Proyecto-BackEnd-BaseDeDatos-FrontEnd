import { Outlet } from "react-router-dom";
import Sidebar from "./Sidebar";
import Header from "./Header";
import SessionBoundary from "../SessionBoundary";
import ShowcaseNotice from "../../demo/ShowcaseNotice";

function MainLayout() {
  return (
    <div className="app-layout">
      <Sidebar />

      <div className="main-area">
        <Header />

        <main className="main-content">
          {import.meta.env.VITE_SHOWCASE === "true" && <ShowcaseNotice />}
          <SessionBoundary>
            <Outlet />
          </SessionBoundary>
        </main>
      </div>
    </div>
  );
}

export default MainLayout;
