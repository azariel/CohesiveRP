import { createContext, useContext, useState, useEffect } from "react";
import type { Dispatch, ReactNode, SetStateAction } from "react";
import type { SharedContextType } from "./SharedContextType";

type SharedContextWrapperType<T = SharedContextType> = {
  /* Set the active module in the center component, which will trigger auto-rendering */
  activeModule: T;
  setActiveModule: Dispatch<SetStateAction<T>>;
  navigateTo: (moduleName: T) => void;
};

const SharedContext = createContext<SharedContextWrapperType<any> | null>(null);

const EXCLUDED_DEBUG_IP = "192.168.0.64";

function resolveHideAvatars(): boolean {
  return false;
  const localIp = import.meta.env.VITE_LOCAL_IP?.trim();
  if (!localIp) return true;
  return localIp !== EXCLUDED_DEBUG_IP;
}

export const AppSharedStoreProvider = ({ children }: { children: ReactNode }) => {
    const [activeModule, setActiveModule] = useState<SharedContextType>(() => {
    try {
      // history.state is attached to the current history entry and survives F5
      if (window.history.state?.moduleName) {
        // Merge: history.state for navigation, localStorage for transient UI state
        const saved = localStorage.getItem("activeModule");
        const parsedSaved = saved ? JSON.parse(saved) : null;

        if (parsedSaved?.moduleName === window.history.state.moduleName) {
          return {
            ...window.history.state,
            currentUserInputValue: parsedSaved.currentUserInputValue ?? "",
            isSceneTrackerOpened: parsedSaved.isSceneTrackerOpened ?? null,
            isCharactersRollsOpened: parsedSaved.isCharactersRollsOpened ?? null,
            hideAvatars: resolveHideAvatars(),
            latestPlayerDescription: parsedSaved.latestPlayerDescription ?? undefined,
          };
        }

        return window.history.state;
      }

      // Fallback: try localStorage matched against current path
      const pathModule = window.location.pathname.replace('/', '');
      const saved = localStorage.getItem("activeModule");
      const parsedSaved = saved ? JSON.parse(saved) : null;

      if (parsedSaved && pathModule && parsedSaved.moduleName === pathModule) {
        return parsedSaved;
      }

      if (pathModule)
        return { moduleName: pathModule };

      return parsedSaved ?? { moduleName: "chats" };
    } catch {
      return { moduleName: "chats" };
    }
  });

  // Persist to localStorage
  useEffect(() => {
    try {
      localStorage.setItem("activeModule", JSON.stringify(activeModule));
    } catch {
      console.error("Failed to save activeModule to localStorage.");
    }
  }, [activeModule]);

  // Listen for back/forward browser buttons
  useEffect(() => {
    const handlePopState = (event: PopStateEvent) => {
    const module = event.state ?? { moduleName: "chats" };
    setActiveModule(module);
  };

    window.addEventListener("popstate", handlePopState);
    return () => window.removeEventListener("popstate", handlePopState);
  }, []);

  // Use this instead of setActiveModule when navigating
  const navigateTo = (module: SharedContextType) => {
    let mergedModule: SharedContextType = module as SharedContextType;

    try {
      const saved = localStorage.getItem("activeModule");
      const parsedSaved = saved ? JSON.parse(saved) : null;

      if (parsedSaved?.moduleName === module.moduleName) {
        mergedModule = {
          ...module,
          currentUserInputValue: parsedSaved.currentUserInputValue ?? "",
          isSceneTrackerOpened: parsedSaved.isSceneTrackerOpened ?? null,
          isCharactersRollsOpened: parsedSaved.isCharactersRollsOpened ?? null,
          hideAvatars: resolveHideAvatars(),
        } as SharedContextType;
      } else {
        mergedModule = {
          ...module,
          isSceneTrackerOpened: parsedSaved?.isSceneTrackerOpened ?? null,
          isCharactersRollsOpened: parsedSaved?.isCharactersRollsOpened ?? null,
          hideAvatars: resolveHideAvatars(),
        } as SharedContextType;
      }
    } catch {
      /* localStorage unavailable/corrupt — fall back to raw module */
    }

    // Push the FULLY MERGED object, so popstate has the same data React state gets
    window.history.pushState(mergedModule, "", `/${module.moduleName}`);
    setActiveModule(mergedModule);
  };

  return (
    <SharedContext.Provider value={{ activeModule, setActiveModule, navigateTo }}>
      {children}
    </SharedContext.Provider>
  );
};

export function sharedContext<T = SharedContextType>() {
  const context = useContext(SharedContext);
  if (!context) {
    console.error("Store shared context was null within AppSharedStoreProvider.");
    throw new Error("sharedContext must be used within AppSharedStoreProvider");
  }
  return context as SharedContextWrapperType<T>;
}